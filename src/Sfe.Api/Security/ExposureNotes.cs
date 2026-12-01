namespace Otools.Net.Sfe.Api.Security;

/// <summary>
/// Shows each request to <see cref="UnannouncedProxy"/> right after <c>UseForwardedHeaders</c>, before any answer:
/// once it has seen what it looks for, a request costs one read.
/// </summary>
public sealed class ExposureNotes(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context, UnannouncedProxy unannouncedProxy)
    {
        unannouncedProxy.Note(context);
        return next(context);
    }
}
