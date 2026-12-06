using System.Security.Claims;

namespace Otools.Net.Sfe.Api.Security.BearerAccess;

/// <summary>
/// Writes into the server's log every request made with an access token that may change something (any method but
/// GET, HEAD, OPTIONS and WebDAV's PROPFIND; a bearer of the API or the password of the network drive), with its
/// answer, its account and the token (agents/docs/features/logs.md; WebDAV's PROPPATCH at debug): what a program
/// did is found again, and told apart from what its account did in the browser. The path only, never the query or
/// the body; never the token's secret.
/// </summary>
public sealed class AccessTokenAudit(RequestDelegate next, ILogger<AccessTokenAudit> logger)
{
    /// <summary>Logs the request when an access token makes it.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        finally
        {
            if (BearerTokens.TokenOf(context) is not null && ChangesSomething(context.Request))
                Write(context, IsDetail(context.Request) ? LogLevel.Debug : LogLevel.Information);
        }
    }

    private static bool ChangesSomething(HttpRequest request) =>
        !HttpMethods.IsGet(request.Method)
        && !HttpMethods.IsHead(request.Method)
        && !HttpMethods.IsOptions(request.Method)
        && !string.Equals(request.Method, "PROPFIND", StringComparison.OrdinalIgnoreCase);

    /// <summary>A network drive's change of an item's dates, or its locks: at debug (clients send many).</summary>
    private static bool IsDetail(HttpRequest request) =>
        string.Equals(request.Method, "PROPPATCH", StringComparison.OrdinalIgnoreCase)
        || string.Equals(request.Method, "LOCK", StringComparison.OrdinalIgnoreCase)
        || string.Equals(request.Method, "UNLOCK", StringComparison.OrdinalIgnoreCase);

    private void Write(HttpContext context, LogLevel level) =>
        logger.Log(
            level,
            "{Method} {Path} answered {Status} to {User}",
            context.Request.Method,
            context.Request.Path.Value,
            context.Response.StatusCode,
            BearerTokens.Describe(context, context.User.FindFirstValue(ClaimTypes.Name))
        );
}
