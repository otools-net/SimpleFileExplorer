using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.FolderRights;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.PropertyReads;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Notes;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// Properties of a file or folder (agents/docs/features/properties.md): details from the disk, a folder's totals from
/// the index, and jobs for what reads the disk at length (a folder counted, a checksum).
/// </summary>
public static class PropertyEndpoints
{
    private static readonly string CountFolderDescription = $"""
        Answers the job, followed with `GET jobs/<id>`. Links are not followed; at most
        {PropertyJobs.MaxCountedEntries:N0} entries (`capped`). One count per caller at a time: a new one stops
        the previous.
        """;

    private const string PhotoDescription =
        "Reads the file's EXIF, XMP, IPTC or QuickTime metadata now (at most 16 MB of it, for 10 s); `fromFile` is "
        + "false when the file can't be opened, and the answer then holds what the index kept (date, camera, ISO, "
        + "place). Empty for a file that isn't a picture or video. `takenAt` is the camera's clock, without a zone; "
        + "`takenAtOffset` its minutes east of UTC when the file says.";

    private const string ComputeChecksumDescription =
        "Answers the job, followed with `GET jobs/<id>`. One checksum per caller at a time: "
        + "a new one stops the previous.";

    /// <summary>Maps the property routes (<c>/files/properties</c>…).</summary>
    public static RouteGroupBuilder MapPropertyEndpoints(this RouteGroupBuilder api)
    {
        var properties = api.MapGroup("/files/properties").WithTags("Files");

        properties
            .MapGet("", GetAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("files.browse at the item; files.download says whether a checksum is offered")
            .WithName("GetProperties")
            .WithSummary("A file's or folder's properties: dates, size, attributes, and what the index knows of it.");
        properties
            .MapGet("/totals", TotalsAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("files.browse at the folder; only the files and folders the caller sees are counted")
            .RequireRateLimiting(RequestLimits.Media)
            .WithName("GetFolderTotals")
            .WithSummary("How many files and folders, and how many bytes, the index has below a folder.");
        properties
            .MapGet("/photo", PhotoAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("files.browse at the file")
            .RequireRateLimiting(RequestLimits.Media)
            .WithName("GetPhotoProperties")
            .WithSummary("The details that a picture or video holds: date taken, camera, exposure, place, keywords.")
            .WithDescription(PhotoDescription);
        properties
            .MapPost("/count", CountAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("files.browse at the folder and at each folder counted (the others are left out)")
            .WithName("CountFolder")
            .WithSummary("Counts a folder's files, folders and bytes on the disk, in the background.")
            .WithDescription(CountFolderDescription);
        properties
            .MapPost("/checksum", ChecksumAsync)
            .RequireRight(Rights.Download)
            .FolderScoped("files.download at the file")
            .WithName("ComputeChecksum")
            .WithSummary("Reads a file whole for its checksum (`sha256`, `sha1` or `md5`), in the background.")
            .WithDescription(ComputeChecksumDescription);
        properties
            .MapGet("/jobs/{id:regex(^[0-9a-f]{{32}}$)}", GetJob)
            .RequireRight(Rights.Browse)
            .NotLibraryPaths()
            .WithName("GetPropertyJob")
            .WithSummary("One of the caller's counts or checksums: its progress, then its result.");
        properties
            .MapDelete("/jobs/{id:regex(^[0-9a-f]{{32}}$)}", CancelJob)
            .RequireRight(Rights.Browse)
            .NotLibraryPaths()
            .WithName("CancelPropertyJob")
            .WithSummary("Stops one of the caller's counts or checksums.");
        return api;
    }

    private static async Task<Results<Ok<ItemProperties>, NotFound>> GetAsync(
        [AsParameters] PropertyServices services,
        LibraryBrowser browser,
        [AsParameters] ItemIndex index,
        string? path,
        CancellationToken cancellationToken
    ) =>
        await DescribeAsync(services, browser, index, path, cancellationToken) is { } described
            ? TypedResults.Ok(described.Properties)
            : TypedResults.NotFound();

    /// <summary>
    /// The properties of the item at <paramref name="path"/> and where it is on the disk; null when the caller doesn't
    /// see it, or it isn't there.
    /// </summary>
    internal static async Task<(ItemProperties Properties, string Full)?> DescribeAsync(
        PropertyServices services,
        LibraryBrowser browser,
        ItemIndex index,
        string? path,
        CancellationToken cancellationToken
    )
    {
        var (properties, _, paths, serverFiles, work, current, _, logger, options) = services;
        var state = await current.GetAsync();
        if (
            Find(state, paths, serverFiles, work, path) is not { } found
            || properties.Describe(found.Path, found.Full) is not { } details
            || browser.ToItem(details.IsFolder ? new DirectoryInfo(found.Full) : new FileInfo(found.Full))
                is not { } item
        )
        {
            return null;
        }

        item = await TryAttachIndexDataAsync(index, item, logger, found.Path, cancellationToken);
        if (found.Path.Length == 0)
            item = item with { Name = paths.RootName };
        var access = new ItemAccessReport(state, paths, options.CurrentValue.Rights.Disabled, serverFiles, work);
        var described = new ItemProperties(
            item,
            details,
            !details.IsFolder && state.Check(paths, found.Path, Rights.Download) == PathVerdict.Allowed,
            access.Of(found.Path, details),
            details.IsFolder ? null : await TryFindNoteAsync(index, state, found, logger, cancellationToken)
        );
        return (described, found.Full);
    }

    /// <summary>
    /// The item with what the index knows of it and the asker's favourite; the disk's properties alone when the index
    /// can't be read (logged).
    /// </summary>
    private static async Task<LibraryItem> TryAttachIndexDataAsync(
        ItemIndex index,
        LibraryItem item,
        ILogger logger,
        string path,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await index.AttachAsync(item, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot read what the index knows of {Path}", path);
            return item;
        }
    }

    /// <summary>The file's description; none when the index can't be read (logged).</summary>
    private static async Task<FileNoteView?> TryFindNoteAsync(
        ItemIndex index,
        AccessState state,
        (string Path, string Full) found,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await index.IndexNotes.FindAsync(found.Full, found.Path, state.User is not null, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot read the description of {Path}", found.Path);
            return null;
        }
    }

    private static async Task<Results<Ok<FolderTotals>, NotFound>> TotalsAsync(
        [AsParameters] PropertyServices services,
        string? path,
        CancellationToken cancellationToken
    )
    {
        var (properties, _, paths, serverFiles, work, current, _, _, _) = services;
        var state = await current.GetAsync();
        if (Find(state, paths, serverFiles, work, path) is not { } found || !Directory.Exists(found.Full))
            return TypedResults.NotFound();
        return TypedResults.Ok(await properties.IndexedTotalsAsync(found.Full, state.Visible(), cancellationToken));
    }

    private static async Task<Results<Ok<PhotoProperties>, NotFound>> PhotoAsync(
        [AsParameters] PropertyServices services,
        PhotoPropertyReads photos,
        string? path,
        CancellationToken cancellationToken
    )
    {
        var (_, _, paths, serverFiles, work, current, _, _, _) = services;
        var state = await current.GetAsync();
        if (Find(state, paths, serverFiles, work, path) is not { } found || !File.Exists(found.Full))
            return TypedResults.NotFound();
        return TypedResults.Ok(await photos.ReadAsync(found.Full, cancellationToken));
    }

    private static async Task<Results<Ok<PropertyJobView>, NotFound>> CountAsync(
        [AsParameters] PropertyServices services,
        CountRequest request
    )
    {
        var (_, jobs, paths, serverFiles, work, current, context, _, _) = services;
        var state = await current.GetAsync();
        if (Find(state, paths, serverFiles, work, request.Path) is not { } found || !Directory.Exists(found.Full))
            return TypedResults.NotFound();
        return TypedResults.Ok(
            jobs.StartCount(
                RequestLimits.Caller(context),
                found.Path,
                found.Full,
                new PropertyAccess(state, paths, serverFiles, work)
            )
        );
    }

    private static async Task<Results<Ok<PropertyJobView>, NotFound, ForbidHttpResult>> ChecksumAsync(
        [AsParameters] PropertyServices services,
        ChecksumRequest request
    )
    {
        var (_, jobs, paths, serverFiles, work, current, context, _, _) = services;
        var state = await current.GetAsync();
        if (Find(state, paths, serverFiles, work, request.Path) is not { } found || !File.Exists(found.Full))
            return TypedResults.NotFound();
        if (
            state.Check(paths, found.Path, Rights.ViewFiles) != PathVerdict.Allowed
            || state.Check(paths, found.Path, Rights.Download) != PathVerdict.Allowed
        )
        {
            return TypedResults.Forbid();
        }

        return TypedResults.Ok(
            jobs.StartChecksum(RequestLimits.Caller(context), found.Path, found.Full, request.Algorithm)
        );
    }

    private static Results<Ok<PropertyJobView>, NotFound> GetJob(PropertyJobs jobs, HttpContext context, string id) =>
        jobs.Get(RequestLimits.Caller(context), id) is { } job ? TypedResults.Ok(job) : TypedResults.NotFound();

    private static Results<NoContent, NotFound> CancelJob(PropertyJobs jobs, HttpContext context, string id) =>
        jobs.Cancel(RequestLimits.Caller(context), id) ? TypedResults.NoContent() : TypedResults.NotFound();

    /// <summary>
    /// The item, canonical and full, when the caller sees it and it isn't one of the server's own files.
    /// </summary>
    private static (string Path, string Full)? Find(
        AccessState state,
        LibraryPaths paths,
        ServerFiles serverFiles,
        WorkFolder work,
        string? path
    )
    {
        if (
            !paths.TryResolve(path, out var full)
            || paths.ToRelative(full) is not { } canonical
            || (!File.Exists(full) && !Directory.Exists(full))
            || FileEndpoints.Protected(full, serverFiles, work)
            || state.Check(paths, canonical, Rights.Browse) != PathVerdict.Allowed
        )
        {
            return null;
        }

        return (canonical, full);
    }

    /// <summary>The caller's access when the count started.</summary>
    private sealed class PropertyAccess(AccessState state, LibraryPaths paths, ServerFiles serverFiles, WorkFolder work)
        : IPropertyAccess
    {
        public bool Sees(string path) => state.Check(paths, path, Rights.Browse) == PathVerdict.Allowed;

        public bool IsProtectedReal(string realPath) => serverFiles.ContainsReal(realPath) || work.Contains(realPath);
    }
}
