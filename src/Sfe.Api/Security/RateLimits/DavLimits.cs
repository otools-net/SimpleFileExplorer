using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Otools.Net.Sfe.Api.Security.RateLimits;

/// <summary>
/// The network drive's limits per account (agents/docs/features/webdav-server.md, §2; a token counts as its account,
/// as <see cref="RequestLimits.Caller"/> says): every WebDAV request (<see cref="Dav"/>), and listings of a folder's
/// entries (<see cref="ListingsAtOnce"/>, counted in the route with <see cref="ShareGates"/>, since one route serves
/// every method). A mounted drive sends many small requests at once; a script flooding them waits its turn.
/// </summary>
public static class DavLimits
{
    /// <summary>Every WebDAV request: a few at once per caller, the rest queued.</summary>
    public const string Dav = "dav";

    /// <summary>WebDAV requests one caller makes at once.</summary>
    public const int Concurrency = 16;

    /// <summary>WebDAV requests one caller may queue.</summary>
    public const int Queue = 500;

    /// <summary>Listings of a folder's entries (PROPFIND, depth 1) one caller makes at once.</summary>
    public const int ListingsAtOnce = 4;

    /// <summary>How long a listing waits for one of the caller's places before it is refused (503).</summary>
    public static readonly TimeSpan ListingWait = TimeSpan.FromSeconds(60);

    /// <summary>Files one caller writes at once (PUT); the others wait.</summary>
    public const int PutsAtOnce = 4;

    /// <summary>How long a PUT waits for one of the caller's places before it is refused (503).</summary>
    public static readonly TimeSpan PutWait = TimeSpan.FromMinutes(2);

    /// <summary>The key of a caller's files being written in <see cref="ShareGates"/>.</summary>
    public static string PutKey(HttpContext context) => "dav-put:" + RequestLimits.Caller(context);

    /// <summary>The key of a caller's listings in <see cref="ShareGates"/>.</summary>
    public static string ListingKey(HttpContext context) => "dav-listing:" + RequestLimits.Caller(context);

    /// <summary>Adds the limits to <paramref name="options"/>.</summary>
    public static void AddPolicies(RateLimiterOptions options) =>
        options.AddPolicy(Dav, context =>
            RateLimitPartition.GetConcurrencyLimiter(RequestLimits.Caller(context), _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = Concurrency,
                QueueLimit = Queue,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            })
        );
}
