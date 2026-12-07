using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// <c>GET /metrics</c> for Prometheus (<see cref="MetricsReport"/>), outside the API and its sessions. Off by default
/// (<c>Sfe:Metrics:Enabled</c>): it then answers 404, as a missing page. On, it answers whoever sends the configured
/// token as <c>Authorization: Bearer</c> (401 otherwise), or, without a token, this computer only
/// (<see cref="LocalVisitor.IsOnThisComputer"/>; 404 for the others). A token shorter than
/// <see cref="MetricsOptions.MinimumTokenLength"/> keeps it closed (404, a warning at start).
/// </summary>
public static class MetricsEndpoints
{
    /// <summary>The page's address.</summary>
    public const string Path = "/metrics";

    /// <summary>The request is for the page.</summary>
    public static bool IsMetrics(PathString path) => path.StartsWithSegments(Path);

    /// <summary>The services behind the page.</summary>
    public static IServiceCollection AddSfeMetrics(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<MetricsOptions>()
            .Bind(configuration.GetSection($"{SfeOptions.SectionName}:{nameof(SfeOptions.Metrics)}"));
        services.AddSingleton<RequestCounts>();
        services.AddSingleton<MeterTotals>();
        services.AddSingleton<MetricsReport>();
        return services;
    }

    /// <summary>Counts every request: first in the pipeline.</summary>
    public static void UseRequestMetrics(this IApplicationBuilder app) => app.UseMiddleware<RequestMetrics>();

    /// <summary>The page, for the callers <see cref="Allows"/> lets in.</summary>
    public static void MapMetricsEndpoint(this IEndpointRouteBuilder app) =>
        app.MapGet(Path, Answer).AllowAnonymous().ExcludeFromDescription();

    /// <summary>
    /// At start: the counters listened to from now (scans run before the first scrape), and a warning when the page is
    /// on but its token can't be used.
    /// </summary>
    public static void Prepare(WebApplication app)
    {
        app.Services.GetRequiredService<MeterTotals>();
        var options = app.Services.GetRequiredService<IOptionsMonitor<MetricsOptions>>().CurrentValue;
        if (options.Enabled && TokenTooShort(options))
        {
            app.Logger.LogWarning(
                "The metrics page stays closed: Sfe:Metrics:Token must have at least {Length} characters",
                MetricsOptions.MinimumTokenLength
            );
        }
    }

    /// <summary>Whether this request may read the page: 200, 401 (wrong or no token) or 404.</summary>
    public static int Allows(HttpContext context, MetricsOptions options)
    {
        if (!options.Enabled || TokenTooShort(options))
            return StatusCodes.Status404NotFound;
        if (string.IsNullOrEmpty(options.Token))
            return LocalVisitor.IsOnThisComputer(context) ? StatusCodes.Status200OK : StatusCodes.Status404NotFound;
        return SendsToken(context.Request, options.Token) ? StatusCodes.Status200OK : StatusCodes.Status401Unauthorized;
    }

    private static IResult Answer(HttpContext context, IOptionsMonitor<MetricsOptions> options, MetricsReport report)
    {
        var status = Allows(context, options.CurrentValue);
        if (status == StatusCodes.Status401Unauthorized)
            context.Response.Headers.WWWAuthenticate = "Bearer";
        context.Response.Headers.CacheControl = "no-store";
        return status == StatusCodes.Status200OK
            ? TypedResults.Text(report.Write(), PrometheusText.ContentType)
            : TypedResults.StatusCode(status);
    }

    private static bool TokenTooShort(MetricsOptions options) =>
        !string.IsNullOrEmpty(options.Token) && options.Token.Length < MetricsOptions.MinimumTokenLength;

    /// <summary>The bearer of the request is the token, compared in fixed time.</summary>
    private static bool SendsToken(HttpRequest request, string token)
    {
        const string Scheme = "Bearer ";
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase))
            return false;
        var sent = SHA256.HashData(Encoding.UTF8.GetBytes(header[Scheme.Length..].Trim()));
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return CryptographicOperations.FixedTimeEquals(sent, expected);
    }
}
