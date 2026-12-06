using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// MKCOL (RFC 4918, §9.3): a new folder, as the web app makes one. A body (which would describe the folder) 415;
/// something already there 405; no folder to make it in 409.
/// </summary>
internal static class DavMkcol
{
    private const string Taken = "Something of this name is already here.";

    /// <summary>Answers a MKCOL.</summary>
    public static async Task HandleAsync(DavRequest request)
    {
        var context = request.Context;
        if (HasBody(context.Request))
        {
            await DavAnswers.TextAsync(
                context,
                StatusCodes.Status415UnsupportedMediaType,
                "A new folder is made from its address alone: the request may not hold a body."
            );
            return;
        }
        var slot = DavSlot.Find(request, request.Segments, out var writable);
        if (slot is null)
            await DavAnswers.TextAsync(context, StatusCodes.Status409Conflict, DavAnswers.NoFolder);
        else if (slot.Taken)
            await DavAnswers.TextAsync(context, StatusCodes.Status405MethodNotAllowed, Taken);
        else if (!writable || !slot.Parent.Access.Has(Rights.CreateFolders))
            await DavRights.RefuseAsync(request, "make folders");
        else
            await CreateAsync(request, slot);
    }

    private static async Task CreateAsync(DavRequest request, DavSlot slot)
    {
        var operations = request.Get<FileOperations>();
        var result = await DavScans.RetryAsync(
            () => operations.CreateFolderAsync(slot.Parent.Relative, slot.Name, request.Actor, CancellationToken.None),
            made => made.Status == FileOperationStatus.ScanRunning,
            request.Aborted
        );
        var context = request.Context;
        await (
            result.Status switch
            {
                FileOperationStatus.Done => Created(context),
                FileOperationStatus.Exists => DavAnswers.TextAsync(
                    context,
                    405,
                    "Something of this name is already here."
                ),
                FileOperationStatus.Invalid => DavAnswers.TextAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    DavAnswers.BadName
                ),
                FileOperationStatus.NotFound => DavAnswers.TextAsync(
                    context,
                    StatusCodes.Status409Conflict,
                    DavAnswers.NoFolder
                ),
                FileOperationStatus.ScanRunning => DavScans.BusyAsync(context),
                _ => DavAnswers.TextAsync(context, StatusCodes.Status500InternalServerError, DavAnswers.DiskRefused),
            }
        );
    }

    private static Task Created(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status201Created;
        return Task.CompletedTask;
    }

    /// <summary>The request sends a body: a length above 0, or one sent in chunks.</summary>
    private static bool HasBody(HttpRequest request) =>
        request.ContentLength > 0 || request.Headers.ContainsKey(HeaderNames.TransferEncoding);
}
