using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>The files the signed-in account opened lately (agents/docs/features/recent-files.md).</summary>
public static class RecentFileEndpoints
{
    private static readonly string RecordDescription = $"""
        The web client records each file of the library opened in its viewer or in a tab of its own. The last
        {RecentFileService.MaxFiles} are kept, newest first; a file opened again moves to the top.
        """;

    /// <summary>Maps the recent file routes (<c>/me/recent-files</c>…).</summary>
    public static RouteGroupBuilder MapRecentFileEndpoints(this RouteGroupBuilder api)
    {
        var recent = api.MapGroup("/me/recent-files").WithTags("Recent files").RequireRight(Rights.RecentFiles);

        recent
            .MapGet("/", ListAsync)
            .FolderScoped("files the subject doesn't see any more show as missing")
            .WithName("GetRecentFiles")
            .WithSummary("The files the signed-in account opened lately in the library, the last opened first.");

        recent
            .MapPost("/", RecordAsync)
            .FolderScoped("files.view at the file")
            .WithName("RecordRecentFile")
            .WithSummary("Records that the account opened a file: it goes to the top of its recent files.")
            .WithDescription(RecordDescription);

        recent
            .MapDelete("/", ClearAsync)
            .FolderScoped("the subject's own list")
            .WithName("ClearRecentFiles")
            .WithSummary("Forgets the account's recent files in the library (the files stay).");

        return api;
    }

    private static async Task<Results<Ok<IReadOnlyList<RecentFileView>>, ForbidHttpResult>> ListAsync(
        RecentFileService service,
        CurrentAccess current,
        LibraryPaths paths,
        MediaClassifier classifier,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        var files = await service.GetAsync(user.Id, state.TenantId, cancellationToken);
        IReadOnlyList<RecentFileView> views = [.. files.Select(f => View(f, paths, classifier, state))];
        return TypedResults.Ok(views);
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult>> RecordAsync(
        RecentFileService service,
        CurrentAccess current,
        LibraryPaths paths,
        RecentFileInput input,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (
            LibraryPaths.NormalizeRelative(input.Path) is not { Length: > 0 } path
            || state.Check(paths, path, Rights.ViewFiles) != PathVerdict.Allowed
            || !paths.TryResolve(path, out var full)
            || !File.Exists(full)
        )
        {
            return TypedResults.NotFound();
        }

        await service.RecordAsync(user.Id, state.TenantId, path, cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ForbidHttpResult>> ClearAsync(
        RecentFileService service,
        CurrentAccess current,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        await service.ClearAsync(user.Id, state.TenantId, cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>A file as the dashboard shows it; one the subject doesn't see any more shows as missing.</summary>
    private static RecentFileView View(
        RecentFileEntry file,
        LibraryPaths paths,
        MediaClassifier classifier,
        AccessState state
    )
    {
        var name = file.Path[(file.Path.LastIndexOf('/') + 1)..];
        var extension = LibraryBrowser.NormalizeExtension(Path.GetExtension(name));
        var exists =
            paths.TryResolve(file.Path, out var full)
            && File.Exists(full)
            && state.At(paths, file.Path) is { IsVisible: true };
        return new RecentFileView(file.Path, name, classifier.Classify(extension), extension, file.OpenedAt, exists);
    }
}
