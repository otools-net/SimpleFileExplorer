using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Core.Access.RightSets;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// <c>GET</c> and <c>HEAD</c> (agents/docs/features/webdav-server.md, §3). A file is a download, since a mounted
/// drive copies files out: it needs <c>files.view</c> and <c>files.download</c> where it is. It is served with the
/// library files' protections (sandboxed, never a type a page could run, saved rather than opened outside media), so
/// a file opened in a browser at its WebDAV address never runs on the app's origin; with ranges and a strong ETag,
/// and without <c>no-store</c> (clients keep files by their ETag). A folder answers a sentence.
/// </summary>
public static class DavFiles
{
    /// <summary>What a folder's address answers when it is read as a file.</summary>
    public const string FolderSentence =
        "This is a folder of SFE's network drive. Open it with a WebDAV client, such as Windows Explorer or macOS "
        + "Finder, to see its files.";

    /// <summary>Answers a GET or HEAD of <paramref name="place"/>.</summary>
    public static async Task GetAsync(HttpContext context, DavPlace place)
    {
        if (place.Info is not FileInfo file)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status200OK, FolderSentence);
            return;
        }
        if (!place.Access.Has(Rights.ViewFiles) || !place.Access.Has(Rights.Download))
        {
            await DavAnswers.TextAsync(
                context,
                StatusCodes.Status403Forbidden,
                "You may see this file, but not download it."
            );
            return;
        }
        await Served(context, file).ExecuteAsync(context);
    }

    private static IResult Served(HttpContext context, FileInfo file)
    {
        var contentType = LibraryEndpoints.ContentTypeOf(file.Name);
        context.Response.Headers[HeaderNames.ContentSecurityPolicy] = SecurityHeaders.FilePolicy;
        return TypedResults.PhysicalFile(
            file.FullName,
            contentType,
            fileDownloadName: LibraryEndpoints.OpensInline(contentType) ? null : file.Name,
            lastModified: file.LastWriteTimeUtc,
            entityTag: new EntityTagHeaderValue(DavEntry.ETagOf(file)),
            enableRangeProcessing: true
        );
    }
}
