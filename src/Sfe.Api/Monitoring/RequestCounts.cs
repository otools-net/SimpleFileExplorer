using System.Collections.Concurrent;
using Otools.Net.Sfe.Api.Endpoints.WebDav;

namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// The requests answered since the server started, by part of the server, method and status, with the time they took
/// (<see cref="RequestMetrics"/> counts them, the metrics page reads them). The keys are bounded: four parts, the
/// usual methods (others count as <c>OTHER</c>) and the status codes.
/// </summary>
public sealed class RequestCounts
{
    private static readonly HashSet<string> KnownMethods = new(StringComparer.Ordinal)
    {
        "GET",
        "HEAD",
        "POST",
        "PUT",
        "PATCH",
        "DELETE",
        "OPTIONS",
        "PROPFIND",
        "PROPPATCH",
        "MKCOL",
        "COPY",
        "MOVE",
        "LOCK",
        "UNLOCK",
    };

    private readonly ConcurrentDictionary<(string Area, string Method, int Status), Tally> _counts = new();

    /// <summary>One request's count and the seconds it took, summed.</summary>
    public sealed class Tally
    {
        private long _count;
        private long _ticks;

        /// <summary>Requests counted.</summary>
        public long Count => Interlocked.Read(ref _count);

        /// <summary>Their time, in seconds.</summary>
        public double Seconds => TimeSpan.FromTicks(Interlocked.Read(ref _ticks)).TotalSeconds;

        internal void Add(TimeSpan took)
        {
            Interlocked.Increment(ref _count);
            Interlocked.Add(ref _ticks, took.Ticks);
        }
    }

    /// <summary>Counts a request answered.</summary>
    public void Add(PathString path, string method, int status, TimeSpan took)
    {
        var known = KnownMethods.Contains(method) ? method : "OTHER";
        _counts.GetOrAdd((AreaOf(path), known, status), _ => new Tally()).Add(took);
    }

    /// <summary>Every count, by part, method and status.</summary>
    public IEnumerable<KeyValuePair<(string Area, string Method, int Status), Tally>> All =>
        _counts.OrderBy(c => c.Key);

    /// <summary>
    /// The part of the server a path belongs to: <c>api</c>, <c>dav</c> (the network drive), <c>monitoring</c>
    /// (health and metrics), <c>web</c> (the client's pages and files).
    /// </summary>
    public static string AreaOf(PathString path) =>
        ApiRoutes.IsApiOrDocument(path) ? "api"
        : DavPaths.IsDav(path) ? "dav"
        : path.StartsWithSegments(HealthEndpoints.Live)
        || path.StartsWithSegments(HealthEndpoints.Ready)
        || MetricsEndpoints.IsMetrics(path)
            ? "monitoring"
        : "web";
}
