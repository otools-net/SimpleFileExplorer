namespace Otools.Net.Sfe.Api.Security.ExposureChecks;

/// <summary>
/// Shows each request to the exposure check (<see cref="UnannouncedProxy"/>, <see cref="ExposureCheck"/>) right after
/// <c>UseForwardedHeaders</c>, before any answer: once each has seen what it looks for, a request costs a few reads.
/// </summary>
public sealed class ExposureNotes(RequestDelegate next)
{
    /// <summary>Shows the request to the exposure check.</summary>
    public Task InvokeAsync(HttpContext context, UnannouncedProxy unannouncedProxy, ExposureCheck exposure)
    {
        unannouncedProxy.Note(context);
        exposure.Note(context);
        return next(context);
    }
}
