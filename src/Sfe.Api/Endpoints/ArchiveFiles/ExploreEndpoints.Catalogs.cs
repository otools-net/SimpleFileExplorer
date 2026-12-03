using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Catalogs;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>The archive asked for: resolved and checked, its format, its catalog opened, and the refusals.</summary>
public static partial class ExploreEndpoints
{
    private static ProblemHttpResult TooManyReads() =>
        TypedResults.Problem(
            $"You opened many archives not read before in a short time ({CatalogBuildLimits.PerMinute} a minute): "
                + $"wait a minute.",
            statusCode: StatusCodes.Status429TooManyRequests
        );

    /// <summary>
    /// The catalog to answer from: the archive's own (on disk); for an archive whose list is encrypted, the one read
    /// with the unlock's password, in memory.
    /// </summary>
    private static ArchiveCatalogState CatalogOf(
        ArchiveCatalogs catalogs,
        ExploredArchive archive,
        string? unlock,
        string? password,
        Func<bool> mayStart
    )
    {
        var (full, canonical, format) = archive;
        var state = catalogs.Get(full, canonical, format, mayStart);
        if (state.Catalog is { } catalog && password is not null && catalog.Summary().NeedsPassword)
            return catalogs.GetInMemory(full, canonical, format, unlock!, password);
        return state;
    }

    /// <summary>
    /// The catalog a listing or a search answers from, with the archive's format and the unlock's password; or
    /// <paramref name="Refused"/>, why there is none (404, 403, 202 while it is read, a problem).
    /// </summary>
    private sealed record OpenedCatalog(
        ArchiveCatalog? Catalog,
        ArchiveFormat Format,
        string? Password,
        IResult? Refused = null
    );

    /// <summary>
    /// The archive at <paramref name="path"/> (<c>files.view</c> at it) and its catalog, its read started when it has
    /// none yet (as the caller's limit allows); the answer is not to be cached.
    /// </summary>
    private static async Task<OpenedCatalog> OpenCatalogAsync(ExploreServices services, string? path, string? unlock)
    {
        var (catalogs, options, _, _, _, unlocks, limits, _, current, context) = services;
        var (full, canonical, refused) = await ResolveAsync(services, path, Rights.ViewFiles);
        if (refused is { } forbidden)
            return new(null, default, null, forbidden ? TypedResults.Forbid() : TypedResults.NotFound());
        if (FormatOf(full, options.CurrentValue) is not { } format)
            return new(null, default, null, NotExplorable());

        context.Response.Headers.CacheControl = "no-store";
        var password = unlocks.PasswordFor(
            unlock,
            (await current.GetAsync()).TenantId,
            ArchiveUnlocks.OwnerOf(context),
            full
        );
        var state = CatalogOf(catalogs, new(full, canonical, format), unlock, password, limits.For(context));
        if (state.Status == ArchiveCatalogStatus.Building)
            return new(null, format, password, TypedResults.Accepted((string?)null, new ArchiveReading(state.Read)));
        if (state.Status == ArchiveCatalogStatus.Limited)
            return new(null, format, password, TooManyReads());
        if (state.Catalog is not { } catalog)
            return new(null, format, password, Unreadable(state.Error));
        return new(catalog, format, password);
    }

    /// <summary>A refusal of <see cref="OpenCatalogAsync"/> as the answer of a listing or a search.</summary>
    private static Results<Ok<T>, Accepted<ArchiveReading>, NotFound, ForbidHttpResult, ProblemHttpResult> Refused<T>(
        IResult refused
    )
    {
        return refused switch
        {
            Accepted<ArchiveReading> reading => reading,
            ForbidHttpResult forbid => forbid,
            ProblemHttpResult problem => problem,
            _ => TypedResults.NotFound(),
        };
    }

    /// <summary>The archive can't be read (422): <paramref name="detail"/> says why.</summary>
    private static ProblemHttpResult Unreadable(string? detail)
    {
        return TypedResults.Problem(detail, statusCode: StatusCodes.Status422UnprocessableEntity, type: UnreadableType);
    }

    /// <summary>
    /// The archive's format when the viewer is offered for it (the client's rule, checked here on its bytes).
    /// </summary>
    private static ArchiveFormat? FormatOf(string full, SfeOptions options)
    {
        ArchiveFormat? format;
        try
        {
            format = ArchiveFormats.Detect(full);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        return
            format is { } found && ArchiveFormats.IsExplorable(found, new FileInfo(full).Length, options.Files.Archives)
            ? found
            : null;
    }

    private static async Task<(string Full, string Canonical, bool? Refused)> ResolveAsync(
        ExploreServices services,
        string? path,
        params string[] rights
    )
    {
        var (paths, serverFiles, work, current) = (
            services.Paths,
            services.ServerFiles,
            services.Work,
            services.Current
        );
        var state = await current.GetAsync();
        if (
            !paths.TryResolve(path, out var full)
            || paths.ToRelative(full) is not { Length: > 0 } canonical
            || !File.Exists(full)
            || FileEndpoints.Protected(full, serverFiles, work)
        )
        {
            return (string.Empty, string.Empty, false);
        }

        foreach (var right in rights)
        {
            if (state.Check(paths, canonical, right) is var verdict and not PathVerdict.Allowed)
                return (full, canonical, verdict != PathVerdict.NotFound);
        }

        return (full, canonical, null);
    }
}
