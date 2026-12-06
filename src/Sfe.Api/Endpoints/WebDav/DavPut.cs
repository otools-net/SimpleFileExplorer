using System.Globalization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.StreamedWrites;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// PUT (RFC 4918, §9.7; agents/docs/features/webdav-server.md, §3): a file written whole. Checked before its body is
/// read (the folder, the rights, the conditions, the name, the size, the free space), streamed into a partial file
/// beside its name (a body of any length, chunked or not), then placed: a new file 201; over a file 204, its old
/// content a previous version (one per token and file per 15 minutes, none of an empty file) and its index row kept.
/// </summary>
internal static class DavPut
{
    private const string MTimeHeader = "X-OC-MTime";

    /// <summary>Answers a PUT.</summary>
    public static async Task HandleAsync(DavRequest request)
    {
        var context = request.Context;
        if (context.Request.Headers.ContainsKey(HeaderNames.ContentRange))
        {
            await DavAnswers.TextAsync(context, 400, "A file is sent whole: a part of one can't be written.");
            return;
        }
        if (await SlotAsync(request) is not { } slot)
            return;
        if (!DavConditions.Hold(context.Request, slot.Existing?.Info))
        {
            await DavConditions.FailedAsync(context);
            return;
        }
        var mayReplace =
            slot.Parent.Access.Has(DavRights.DeleteRight(request))
            && (slot.Existing is not { } there || DavRights.MayRemove(request, there, slot.Parent));
        if (slot.Existing is not null && !mayReplace)
        {
            await DavRights.RefuseAsync(request, "write over this file");
            return;
        }
        using var place = await PlaceAsync(request);
        if (place is null)
            return;
        await WriteAsync(request, slot, mayReplace);
    }

    /// <summary>Where the file goes, when the request may write a file there; else answered.</summary>
    private static async Task<DavSlot?> SlotAsync(DavRequest request)
    {
        var context = request.Context;
        var slot = DavSlot.Find(request, request.Segments, out var writable);
        if (slot is null)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status409Conflict, DavAnswers.NoFolder);
            return null;
        }
        if (slot.Existing is { IsFolder: true })
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status405MethodNotAllowed, DavAnswers.FolderThere);
            return null;
        }
        if (!writable || (slot.Taken && slot.Existing is null))
        {
            await DavRights.RefuseAsync(request, "write this file");
            return null;
        }
        if (!slot.Parent.Access.Has(Rights.UploadFiles))
        {
            await DavRights.RefuseAsync(request, "add files");
            return null;
        }
        return slot;
    }

    /// <summary>One of the caller's places to write a file (4 at once); null once answered 503.</summary>
    private static async Task<IDisposable?> PlaceAsync(DavRequest request)
    {
        var place = await request.Services.Gates.EnterAsync(
            DavLimits.PutKey(request.Context),
            DavLimits.PutsAtOnce,
            DavLimits.PutWait,
            request.Aborted
        );
        if (place is null)
            await DavAnswers.BusyAsync(request.Context, "Too many files are being written for your account at once.");
        return place;
    }

    private static async Task WriteAsync(DavRequest request, DavSlot slot, bool mayReplace)
    {
        var context = request.Context;
        // A file of any size: the server's usual limit of a request's body is for the API.
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = null;
        var files = request.Get<StreamedFiles>();
        var (begun, file) = await files.BeginAsync(slot.Parent.Relative, slot.Name, LengthOf(context), request.Aborted);
        if (file is null)
        {
            await RefusedAsync(request, begun);
            return;
        }
        await using (file)
        {
            var written = await ReadBodyAsync(request, files, file);
            if (written is null)
                return;
            if (written != StreamedStatus.Done)
            {
                await RefusedAsync(request, written.Value);
                return;
            }
            await PlaceFileAsync(request, file, mayReplace);
        }
    }

    /// <summary>The body written into the file: how it ended; null when the client went away.</summary>
    private static async Task<StreamedStatus?> ReadBodyAsync(DavRequest request, StreamedFiles files, StreamedFile file)
    {
        try
        {
            return await files.WriteAsync(file, request.Context.Request.Body, request.Aborted);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException)
        {
            if (request.Aborted.IsCancellationRequested || ex is BadHttpRequestException)
                return null;
            request.Services.Logger.LogWarning(
                ex,
                "A file sent through WebDAV could not be written: {Path}",
                file.Canonical
            );
            return StreamedStatus.Failed;
        }
    }

    private static async Task PlaceFileAsync(DavRequest request, StreamedFile file, bool mayReplace)
    {
        var (space, context) = (request.Space, request.Context);
        var token = BearerTokens.TokenOf(context)?.Id;
        var windows = context.RequestServices.GetRequiredService<DavVersionWindows>();
        var keep =
            !DavRights.DeleteRight(request).Equals(Rights.DeletePermanently, StringComparison.Ordinal)
            && windows.Keeps(space.Tenant.Id, token, file.Canonical);
        var modified = ModifiedOf(context);
        var placing = request.Get<StreamedPlacing>();
        var (status, trashId) = await DavScans.RetryAsync(
            () =>
                placing.PlaceAsync(
                    file,
                    new StreamedPlace(request.Actor, mayReplace, keep, modified),
                    CancellationToken.None
                ),
            placed => placed.Status == StreamedStatus.ScanRunning,
            request.Aborted
        );
        if (trashId is not null)
            windows.Kept(space.Tenant.Id, token, file.Canonical);
        if (status is not (StreamedStatus.Done or StreamedStatus.Replaced))
        {
            await RefusedAsync(request, status);
            return;
        }
        if (modified is not null)
            context.Response.Headers[MTimeHeader] = "accepted";
        if (new FileInfo(file.Target) is { Exists: true } written)
            context.Response.Headers.ETag = DavEntry.ETagOf(written);
        context.Response.StatusCode =
            status == StreamedStatus.Done ? StatusCodes.Status201Created : StatusCodes.Status204NoContent;
    }

    /// <summary>The answer to a file that was not written.</summary>
    private static Task RefusedAsync(DavRequest request, StreamedStatus status)
    {
        var context = request.Context;
        return status switch
        {
            StreamedStatus.NotFound => DavAnswers.TextAsync(
                context,
                StatusCodes.Status409Conflict,
                DavAnswers.NoFolder
            ),
            StreamedStatus.IsFolder => DavAnswers.TextAsync(
                context,
                StatusCodes.Status405MethodNotAllowed,
                DavAnswers.FolderThere
            ),
            StreamedStatus.Invalid => DavAnswers.TextAsync(context, StatusCodes.Status403Forbidden, DavAnswers.BadName),
            StreamedStatus.Exists => DavConditions.FailedAsync(context),
            StreamedStatus.Unwritable => DavAnswers.TextAsync(
                context,
                StatusCodes.Status403Forbidden,
                "This file is a link, or marked read-only on the server: it can't be written over."
            ),
            StreamedStatus.TooLarge => DavAnswers.TextAsync(
                context,
                StatusCodes.Status413PayloadTooLarge,
                "This file is larger than a file may be in this space."
            ),
            StreamedStatus.NoRoom => DavAnswers.TextAsync(
                context,
                StatusCodes.Status507InsufficientStorage,
                DavAnswers.NoRoom
            ),
            StreamedStatus.ScanRunning => DavScans.BusyAsync(context),
            _ => DavAnswers.TextAsync(context, StatusCodes.Status500InternalServerError, DavAnswers.DiskRefused),
        };
    }

    /// <summary>The file's length when the client says it (<c>Content-Length</c>, or Finder's own header).</summary>
    private static long? LengthOf(HttpContext context)
    {
        if (context.Request.ContentLength is { } length)
            return length;
        return long.TryParse(
            context.Request.Headers["X-Expected-Entity-Length"].ToString(),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var expected
        )
            ? expected
            : null;
    }

    /// <summary>The date the client gives the file (<c>X-OC-MTime</c>, seconds since 1970), when it is one.</summary>
    private static DateTimeOffset? ModifiedOf(HttpContext context) =>
        long.TryParse(
            context.Request.Headers[MTimeHeader].ToString(),
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out var seconds
        ) && seconds is > 0 and < 253_402_300_800
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
}
