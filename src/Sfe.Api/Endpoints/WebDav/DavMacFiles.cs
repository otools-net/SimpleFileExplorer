using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// macOS Finder's own files (agents/docs/features/webdav-server.md, §5): <c>._name</c> beside each file (its
/// resource fork and Finder tags) and <c>.DS_Store</c> in each folder. With <c>WebDav:MacMetadata</c> at
/// <see cref="MacMetadata.Discard"/> (the default), a PUT of one answers 201 and writes nothing, a DELETE 204, and
/// nothing else finds them: the library holds no such clutter for every other client.
/// </summary>
internal static class DavMacFiles
{
    /// <summary>A name Finder writes for itself.</summary>
    public static bool IsMetadata(string name) =>
        name.StartsWith("._", StringComparison.Ordinal) || name.Equals(".DS_Store", StringComparison.OrdinalIgnoreCase);

    /// <summary>The space throws away Finder's file <paramref name="name"/>.</summary>
    public static bool Discards(DavSpace space, string name) =>
        space.Options.WebDav.MacMetadata == MacMetadata.Discard && IsMetadata(name);

    /// <summary>
    /// A write of a file thrown away: a PUT read to its end and answered 201, a DELETE 204; anything else finds
    /// nothing (404).
    /// </summary>
    public static async Task AnswerAsync(HttpContext context)
    {
        var method = context.Request.Method;
        if (HttpMethods.IsPut(method))
        {
            // Read whole within the server's usual body limit: Finder's own files are small.
            await context.Request.Body.CopyToAsync(Stream.Null, context.RequestAborted);
            context.Response.StatusCode = StatusCodes.Status201Created;
        }
        else if (HttpMethods.IsDelete(method))
        {
            context.Response.StatusCode = StatusCodes.Status204NoContent;
        }
        else
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status404NotFound, DavAnswers.Missing);
        }
    }
}
