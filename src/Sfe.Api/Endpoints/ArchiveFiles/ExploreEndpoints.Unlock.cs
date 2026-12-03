using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Catalogs;
using Otools.Net.Sfe.Core.Files.Compression.Reading;
using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>An archive unlocked: its password checked on its encrypted list or smallest encrypted file.</summary>
public static partial class ExploreEndpoints
{
    private static async Task<
        Results<Ok<ArchiveUnlocked>, Accepted<ArchiveReading>, NotFound, ForbidHttpResult, ProblemHttpResult>
    > Unlock(
        [AsParameters] ExploreServices services,
        ILoggerFactory loggers,
        ArchiveUnlockRequest request,
        CancellationToken cancellationToken
    )
    {
        var (catalogs, options, _, _, _, unlocks, limits, _, current, context) = services;
        var (full, canonical, refused) = await ResolveAsync(services, request.Path, Rights.ViewFiles);
        if (refused is { } forbidden)
            return forbidden ? TypedResults.Forbid() : TypedResults.NotFound();
        if (FormatOf(full, options.CurrentValue) is not { } format)
            return NotExplorable();
        if (string.IsNullOrEmpty(request.Password) || request.Password.Length > 1024)
            return TypedResults.Problem("Enter the archive's password.", statusCode: StatusCodes.Status400BadRequest);
        var state = catalogs.Get(full, canonical, format, limits.For(context));
        if (state.Status == ArchiveCatalogStatus.Building)
            return TypedResults.Accepted((string?)null, new ArchiveReading(state.Read));
        if (state.Status == ArchiveCatalogStatus.Limited)
            return TooManyReads();
        if (state.Catalog is not { } catalog)
        {
            return TypedResults.Problem(
                state.Error,
                statusCode: StatusCodes.Status422UnprocessableEntity,
                type: UnreadableType
            );
        }

        var log = loggers.CreateLogger("Sfe.Api.Archives");
        var opens = await Task.Run(
            () => Opens(full, format, catalog, request.Password, options.CurrentValue.Files.Archives),
            cancellationToken
        );
        if (opens is null)
        {
            return TypedResults.Problem(
                "Nothing in this archive is protected by a password.",
                statusCode: StatusCodes.Status409Conflict,
                type: NotProtectedType
            );
        }

        var access = await current.GetAsync();
        if (opens is false)
        {
            // Never the password: who tried, on what.
            log.LogWarning(
                "Wrong password for the archive {Archive} by {User} from {Address}.",
                canonical,
                access.User?.UserName ?? "a visitor",
                context.Connection.RemoteIpAddress
            );
            return TypedResults.Problem(
                "That password doesn't open this archive.",
                statusCode: StatusCodes.Status422UnprocessableEntity,
                type: WrongPasswordType
            );
        }
        log.LogInformation("Archive {Archive} unlocked by {User}.", canonical, access.User?.UserName ?? "a visitor");
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(
            new ArchiveUnlocked(unlocks.Add(access.TenantId, ArchiveUnlocks.OwnerOf(context), full, request.Password))
        );
    }

    /// <summary>
    /// Whether <paramref name="password"/> opens the archive: its encrypted list read (its first entry), else its
    /// smallest encrypted file read through (up to <see cref="TryBytes"/>: the checks of zip and RAR come first, AES'
    /// at the end); null when nothing in it is encrypted.
    /// </summary>
    private static bool? Opens(
        string full,
        ArchiveFormat format,
        ArchiveCatalog catalog,
        string password,
        ArchiveOptions settings
    )
    {
        var maxList = settings.MaxSevenZipListMegabytes * 1024L * 1024;
        try
        {
            if (catalog.Summary().NeedsPassword)
            {
                // The list decrypts (its first entry read) or the reader says the password is wrong.
                _ = ArchiveReader
                    .ReadEntries(full, format, password: password, maxSevenZipList: maxList)
                    .Take(1)
                    .ToList();
                return true;
            }
            if (catalog.SmallestEncrypted() is not { } file)
                return null;
            using var data = ArchiveReader.OpenEntry(
                full,
                format,
                file.Entry,
                password,
                new EntryLimits(settings.MaxSkippedMegabytes * 1024L * 1024, maxList)
            );
            var buffer = new byte[64 * 1024];
            for (long read = 0, got; read < TryBytes && (got = data.Read(buffer)) > 0; read += got) { }
            return true;
        }
        catch (ArchiveException error) when (error.NeedsPassword)
        {
            return false;
        }
        catch (ArchiveException error) when (error.TooFar)
        {
            // Too costly to try (deep in a solid block): taken unchecked; a wrong one fails when a file is opened.
            return true;
        }
        catch (ArchiveException)
        {
            // Garbage after the checks (a wrong ZipCrypto password passing its 1-byte check): not opened.
            return false;
        }
    }
}
