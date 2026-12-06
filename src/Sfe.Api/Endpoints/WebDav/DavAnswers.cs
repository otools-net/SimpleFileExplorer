using Microsoft.Net.Http.Headers;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The network drive's short answers: a status with one sentence as plain text (WebDAV clients show it, if anything),
/// <c>OPTIONS</c>, and RFC 4918's error bodies. Never a path outside the space, a version or an exception's text.
/// </summary>
public static class DavAnswers
{
    /// <summary>What the network drive answers to (locks come with F1.3).</summary>
    public const string Allowed = "OPTIONS, PROPFIND, PROPPATCH, GET, HEAD, PUT, DELETE, MKCOL, COPY, MOVE";

    /// <summary>The WebDAV classes SFE answers to (class 2, locks, comes with F1.3).</summary>
    public const string Classes = "1";

    /// <summary>Said of an address that names nothing the caller may see.</summary>
    public const string Missing = "There is nothing at this address, or you may not see it.";

    /// <summary>Said of a write whose folder is not there (RFC 4918: 409).</summary>
    public const string NoFolder = "The folder this would go into is not there, or you may not see it.";

    /// <summary>Said of a file written where a folder is.</summary>
    public const string FolderThere = "There is a folder of this name here.";

    /// <summary>Said of a name the server or SFE can't use.</summary>
    public const string BadName =
        "This name can't be used here: the server's system refuses it, SFE keeps it for itself, or the full path is "
        + "too long.";

    /// <summary>Said when the volume would keep too little free space.</summary>
    public const string NoRoom = "There is not enough free space left on the server's drive for this.";

    /// <summary>Said when the disk refused a change.</summary>
    public const string DiskRefused =
        "The server's drive refused this change: a file may be in use, or the server may not change files there.";

    /// <summary>Answers <paramref name="status"/> with <paramref name="sentence"/>.</summary>
    public static async Task TextAsync(HttpContext context, int status, string sentence)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "text/plain; charset=utf-8";
        await context.Response.WriteAsync(sentence, context.RequestAborted);
    }

    /// <summary>
    /// What <c>OPTIONS</c> says (RFC 4918, §10.1): the classes, the methods, and <c>MS-Author-Via</c>, which tells
    /// Office to use WebDAV.
    /// </summary>
    public static void Options(HttpResponse response)
    {
        response.StatusCode = StatusCodes.Status200OK;
        AddCapabilities(response.Headers);
        response.Headers.Allow = Allowed;
        response.ContentLength = 0;
    }

    /// <summary>The headers that tell a client the server speaks WebDAV.</summary>
    public static void AddCapabilities(IHeaderDictionary headers)
    {
        headers["DAV"] = Classes;
        headers["MS-Author-Via"] = "DAV";
    }

    /// <summary>A method the network drive doesn't take: 405 with the methods it takes.</summary>
    public static Task NotAllowedAsync(HttpContext context)
    {
        context.Response.Headers.Allow = Allowed;
        return TextAsync(
            context,
            StatusCodes.Status405MethodNotAllowed,
            "SFE's network drive doesn't take this kind of request."
        );
    }

    /// <summary>
    /// A PROPFIND of every level below a folder (<c>Depth: infinity</c>), refused as RFC 4918 §9.1 allows: 403
    /// with <c>propfind-finite-depth</c>.
    /// </summary>
    public static async Task InfiniteDepthAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/xml; charset=utf-8";
        await context.Response.WriteAsync(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><d:error xmlns:d=\"DAV:\"><d:propfind-finite-depth/></d:error>",
            context.RequestAborted
        );
    }

    /// <summary>Too many listings of the caller at once: 503, to try again shortly.</summary>
    public static Task BusyAsync(HttpContext context) =>
        BusyAsync(context, "Too many folders are being listed for your account at once.");

    /// <summary>Too many requests of a kind at once (<paramref name="what"/>): 503, to try again shortly.</summary>
    public static Task BusyAsync(HttpContext context, string what)
    {
        context.Response.Headers[HeaderNames.RetryAfter] = "30";
        return TextAsync(context, StatusCodes.Status503ServiceUnavailable, what + " Try again in a moment.");
    }
}
