namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// Health checks and metrics in <c>Program.cs</c> (agents/docs/features/health-and-metrics.md): their services, the
/// request counter first in the pipeline, and their routes outside the API.
/// </summary>
public static class MonitoringSetup
{
    /// <summary>The services of <see cref="HealthEndpoints"/> and <see cref="MetricsEndpoints"/>.</summary>
    public static IServiceCollection AddSfeMonitoring(this IServiceCollection services, IConfiguration configuration) =>
        services.AddSfeHealth().AddSfeMetrics(configuration);

    /// <summary>
    /// The metrics' counters listened to from now, and every request counted (refusals and errors too): call it
    /// before any other middleware.
    /// </summary>
    public static void UseSfeMonitoring(this WebApplication app)
    {
        MetricsEndpoints.Prepare(app);
        app.UseRequestMetrics();
    }

    /// <summary><c>/health/live</c>, <c>/health/ready</c> and <c>/metrics</c>.</summary>
    public static void MapSfeMonitoring(this IEndpointRouteBuilder app)
    {
        app.MapHealthEndpoints();
        app.MapMetricsEndpoint();
    }
}
