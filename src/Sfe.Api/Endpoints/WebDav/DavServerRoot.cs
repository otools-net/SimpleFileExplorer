namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// What WebDAV clients ask outside <c>/dav</c> (agents/docs/features/webdav-server.md, §1). Windows' WebClient and
/// Office send <c>OPTIONS</c> to the server's root before they use a folder below it: while WebDAV is on in a space,
/// an <c>OPTIONS</c> outside <c>/dav</c> and <c>/api</c> that is not a browser's CORS pre-flight answers 200 with the
/// WebDAV headers and nothing else. Office's FrontPage probes (<c>/_vti_bin</c>, <c>/_vti_inf.html</c>) answer 404,
/// not the client's page.
/// </summary>
public sealed class DavServerRoot(RequestDelegate next)
{
    /// <summary>Answers the WebDAV probes, hands anything else on.</summary>
    public async Task InvokeAsync(HttpContext context, DavSpaces spaces)
    {
        var path = context.Request.Path;
        if (DavPaths.IsOfficeProbe(path))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        if (IsRootProbe(context) && (await spaces.NamesOnAsync(context.RequestAborted)).Count > 0)
        {
            DavAnswers.Options(context.Response);
            return;
        }
        await next(context);
    }

    /// <summary>
    /// An OPTIONS outside the network drive and the API that no browser sends before a cross-site call.
    /// </summary>
    private static bool IsRootProbe(HttpContext context) =>
        HttpMethods.IsOptions(context.Request.Method)
        && !DavPaths.IsDav(context.Request.Path)
        && !ApiRoutes.IsApiOrDocument(context.Request.Path)
        && !context.Request.Headers.ContainsKey("Access-Control-Request-Method");
}
