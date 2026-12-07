using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// The details panel's one request (agents/docs/features/details-panel.md): an item's properties, with how many
/// previous versions and public links it has and the photo details the index kept, so that following the selection
/// costs one request per item.
/// </summary>
public static class FileDetailsEndpoints
{
    private const string GetDescription = """
        The answer of `GET files/properties`, plus `versions` (files the caller may open), `shares` (the caller's own
        working links of this very item, when it may share it) and `photo` (the index's columns of a picture or video,
        once a scan has read them). Nothing here reads the file: `GET files/properties/photo` does, for the lens,
        exposure, title and keywords.
        """;

    /// <summary>Maps <c>GET /files/details</c>.</summary>
    public static RouteGroupBuilder MapFileDetailsEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/files/details", GetAsync)
            .WithTags("Files")
            .RequireRight(Rights.Browse)
            .FolderScoped("files.browse at the item; files.view for its versions, files.share for its links")
            .WithName("GetFileDetails")
            .WithSummary(
                "What the details panel shows of a file or folder: properties, versions, links, photo details."
            )
            .WithDescription(GetDescription);
        return api;
    }

    private static async Task<Results<Ok<FileDetails>, NotFound>> GetAsync(
        [AsParameters] PropertyServices services,
        [AsParameters] ItemIndex index,
        [AsParameters] FileDetailsServices more,
        string? path,
        CancellationToken cancellationToken
    )
    {
        var found = await PropertyEndpoints.DescribeAsync(services, more.Browser, index, path, cancellationToken);
        if (found is not ({ } properties, { } full))
            return TypedResults.NotFound();

        var state = await services.Current.GetAsync();
        var canonical = properties.Details.Path;
        var file = !properties.Details.IsFolder;
        return TypedResults.Ok(
            new FileDetails(
                properties.Item,
                properties.Details,
                properties.CanChecksum,
                properties.Access,
                file ? await VersionsAsync(state, services.Paths, more.Versions, canonical, cancellationToken) : null,
                await SharesAsync(state, services.Paths, more.Shares, canonical, cancellationToken),
                file ? await more.Photos.IndexedAsync(full, cancellationToken) : null,
                properties.Note
            )
        );
    }

    /// <summary>The file's versions, for whoever may open it (as `GET files/versions`).</summary>
    private static async Task<int?> VersionsAsync(
        AccessState state,
        LibraryPaths paths,
        PreviousVersions versions,
        string canonical,
        CancellationToken cancellationToken
    ) =>
        state.Check(paths, canonical, Rights.ViewFiles) == PathVerdict.Allowed
            ? await versions.CountAsync(canonical, cancellationToken)
            : null;

    /// <summary>The caller's own links of the item, when it may share it (as `POST me/shares`).</summary>
    private static async Task<int?> SharesAsync(
        AccessState state,
        LibraryPaths paths,
        PublicShareCounts shares,
        string canonical,
        CancellationToken cancellationToken
    )
    {
        var canShare =
            state.User is not null
            && canonical.Length > 0
            && state.Check(paths, canonical, Rights.Share) == PathVerdict.Allowed;
        return canShare
            ? await shares.CountOwnAsync(state.User!.Id, state.TenantId, canonical, cancellationToken)
            : null;
    }
}
