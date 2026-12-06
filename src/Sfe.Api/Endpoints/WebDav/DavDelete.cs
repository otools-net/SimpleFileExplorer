using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// DELETE (RFC 4918, §9.6): a file or a whole folder to the trash (for good in a space that always deletes so), with
/// the web app's rights: to delete at the item, at its folder, and everywhere below a folder.
/// </summary>
internal static class DavDelete
{
    /// <summary>Answers a DELETE.</summary>
    public static async Task HandleAsync(DavRequest request)
    {
        var context = request.Context;
        var segments = request.Segments;
        var (space, serverFiles) = (request.Space, request.Services.ServerFiles);
        if (DavPlaces.Find(space, segments, serverFiles) is not { } place)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status404NotFound, DavAnswers.Missing);
            return;
        }
        var depth = context.Request.Headers["Depth"].ToString();
        if (place.IsFolder && depth.Length > 0 && !depth.Equals("infinity", StringComparison.OrdinalIgnoreCase))
        {
            await DavAnswers.TextAsync(context, 400, "A folder is deleted whole: its Depth must be infinity.");
            return;
        }
        var parent = DavPlaces.Find(space, segments.Take(segments.Count - 1).ToList(), serverFiles);
        if (
            parent is null
            || FileEndpoints.ProtectedFromWrites(place.Info.FullName, serverFiles, space.Work)
            || !DavRights.MayRemove(request, place, parent)
        )
        {
            await DavRights.RefuseAsync(request, "delete this");
            return;
        }
        await DeleteAsync(request, place);
    }

    private static async Task DeleteAsync(DavRequest request, DavPlace place)
    {
        var result = await RemoveAsync(request, place);
        var context = request.Context;
        await (
            result.Status switch
            {
                FileOperationStatus.Done => NoContent(context),
                FileOperationStatus.NotFound => DavAnswers.TextAsync(context, 404, DavAnswers.Missing),
                FileOperationStatus.ScanRunning => DavScans.BusyAsync(context),
                FileOperationStatus.TrashUnavailable => DavAnswers.TextAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    "This folder can't go to the trash: it is on another drive and holds links. Delete it in the "
                        + "web app instead, which can delete it for good."
                ),
                _ => DavAnswers.TextAsync(context, StatusCodes.Status500InternalServerError, DavAnswers.DiskRefused),
            }
        );
    }

    /// <summary>
    /// <paramref name="place"/> deleted (to the trash unless the space always deletes for good), a scan of it waited
    /// for; also what MOVE and COPY do to an item they replace.
    /// </summary>
    public static Task<FileOperationResult> RemoveAsync(DavRequest request, DavPlace place)
    {
        var deletes = request.Get<FileDeletes>();
        var permanent = DavRights.DeleteRight(request) == Rights.DeletePermanently;
        return DavScans.RetryAsync(
            () => deletes.DeleteAsync(place.Relative, permanent, request.Actor, CancellationToken.None),
            deleted => deleted.Status == FileOperationStatus.ScanRunning,
            request.Aborted
        );
    }

    private static Task NoContent(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status204NoContent;
        return Task.CompletedTask;
    }
}
