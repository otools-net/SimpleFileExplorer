using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// The probes of Docker, Kubernetes and load balancers (agents/docs/features/health-and-metrics.md), outside the API
/// (<c>/api</c>): they answer before the setup and during an update, never ask for a session, and say only
/// <c>Healthy</c>, <c>Degraded</c> or <c>Unhealthy</c>, nothing about the version, paths or databases. <c>/health</c>
/// itself is the client's Library health page.
/// </summary>
public static class HealthEndpoints
{
    /// <summary>The process answers (liveness): nothing else is checked.</summary>
    public const string Live = "/health/live";

    /// <summary>The server can take visitors (readiness): <see cref="ReadinessCheck"/>.</summary>
    public const string Ready = "/health/ready";

    private const string ReadyTag = "ready";

    /// <summary>The checks behind the routes.</summary>
    public static IServiceCollection AddSfeHealth(this IServiceCollection services)
    {
        services.AddSingleton<ReadinessCheck>();
        services.AddHealthChecks().AddCheck<ReadinessCheck>("ready", tags: [ReadyTag]);
        return services;
    }

    /// <summary><see cref="Live"/> and <see cref="Ready"/>, for anyone (GET and HEAD).</summary>
    public static void MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        Map(app, Live, _ => false);
        Map(app, Ready, check => check.Tags.Contains(ReadyTag));
    }

    private static void Map(IEndpointRouteBuilder app, string pattern, Func<HealthCheckRegistration, bool> predicate) =>
        app.MapHealthChecks(pattern, new HealthCheckOptions { Predicate = predicate })
            .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]))
            .AllowAnonymous();
}
