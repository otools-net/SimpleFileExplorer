using System.Diagnostics;

namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// Counts every request in <see cref="RequestCounts"/>, first in the pipeline so that refusals and errors count too.
/// Always on: a few additions per request, whether the metrics page is on or not.
/// </summary>
public sealed class RequestMetrics(RequestDelegate next, RequestCounts counts)
{
    /// <summary>Hands the request on, then counts it.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        var path = context.Request.Path;
        try
        {
            await next(context);
        }
        finally
        {
            counts.Add(path, context.Request.Method, context.Response.StatusCode, Stopwatch.GetElapsedTime(started));
        }
    }
}
