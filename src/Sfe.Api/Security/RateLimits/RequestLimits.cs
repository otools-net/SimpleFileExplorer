using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Otools.Net.Sfe.Api.Security.SessionCookies;

namespace Otools.Net.Sfe.Api.Security.RateLimits;

/// <summary>
/// Limits per caller (the signed-in account, else the network address) on routes that cost the server much more than
/// the request: ffmpeg (thumbnails, probes, streams), reading folders (covers), queries over the whole index (search),
/// large uploads (editor). A browser never meets them (it opens about 6 connections per server and queues the rest);
/// a script flooding them waits its turn instead of taking the server from everyone else (guests included).
/// </summary>
public static class RequestLimits
{
    /// <summary>ffmpeg and folder reads: requests of one caller at once, the next ones queued.</summary>
    public const string Media = "media";

    /// <summary>Searches of the index per minute and caller.</summary>
    public const string Search = "search";

    /// <summary>
    /// Suggestions of the search box per minute and caller: one per pause in typing, apart from the searches so that
    /// typing never uses them up.
    /// </summary>
    public const string Suggest = "suggest";

    /// <summary>Uploads of edited pictures (up to 200 MB each, held in memory): one at a time per caller.</summary>
    public const string Upload = "upload";

    /// <summary>
    /// Chunks of resumable uploads (16 MB at most, streamed to disk): a few at once per caller, the rest queued.
    /// </summary>
    public const string Chunks = "chunks";

    /// <summary>
    /// Passwords tried on archives per minute and caller: a guess costs CPU (7z: 2^19 SHA-256 rounds).
    /// </summary>
    public const string Unlock = "unlock";

    /// <summary>
    /// A connection's files (listings, reads, zips): requests of one caller at once, the next ones queued. Each holds
    /// a provider's answer; the provider's own limits are kept per connection (<c>ConnectionGates</c>).
    /// </summary>
    public const string Connections = "connections";

    /// <summary>
    /// Test messages per minute and caller (Administration › System › E-mail): each reaches an SMTP server and a
    /// mailbox, and holds the request up to a minute.
    /// </summary>
    public const string TestMail = "test-mail";

    /// <summary>Test messages per minute and caller.</summary>
    public const int TestMailsPerMinute = 5;

    /// <summary>
    /// Tests of the single sign-on provider per minute and caller (Administration › System › Single sign-on): each
    /// calls the provider, and holds the request up to a minute.
    /// </summary>
    public const string TestSingleSignOn = "test-sso";

    /// <summary>Tests of the single sign-on provider per minute and caller.</summary>
    public const int SingleSignOnTestsPerMinute = 5;

    /// <summary>Requests to connections one caller makes at once.</summary>
    public const int ConnectionConcurrency = 6;

    /// <summary>Requests to connections one caller may queue.</summary>
    public const int ConnectionQueue = 100;

    /// <summary>Passwords tried on archives per minute and caller.</summary>
    public const int UnlocksPerMinute = 10;

    /// <summary>Media requests one caller makes at once.</summary>
    public const int MediaConcurrency = 8;

    /// <summary>Media requests one caller may queue.</summary>
    public const int MediaQueue = 500;

    /// <summary>Searches per minute and caller.</summary>
    public const int SearchesPerMinute = 240;

    /// <summary>Suggestions per minute and caller.</summary>
    public const int SuggestionsPerMinute = 300;

    /// <summary>Adds the rate limits to <paramref name="options"/>.</summary>
    public static void AddPolicies(RateLimiterOptions options)
    {
        options.AddPolicy(Media, context =>
            RateLimitPartition.GetConcurrencyLimiter(Caller(context), _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = MediaConcurrency,
                QueueLimit = MediaQueue,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            })
        );
        options.AddPolicy(Connections, context => ConnectionsPartition(Caller(context)));
        options.AddPolicy(Search, context =>
            RateLimitPartition.GetFixedWindowLimiter(Caller(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = SearchesPerMinute,
                Window = TimeSpan.FromMinutes(1),
            })
        );
        options.AddPolicy(Suggest, context =>
            RateLimitPartition.GetFixedWindowLimiter(Caller(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = SuggestionsPerMinute,
                Window = TimeSpan.FromMinutes(1),
            })
        );
        options.AddPolicy(TestMail, context =>
            RateLimitPartition.GetFixedWindowLimiter(Caller(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = TestMailsPerMinute,
                Window = TimeSpan.FromMinutes(1),
            })
        );
        options.AddPolicy(TestSingleSignOn, context =>
            RateLimitPartition.GetFixedWindowLimiter(Caller(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = SingleSignOnTestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
            })
        );
        options.AddPolicy(Unlock, context =>
            RateLimitPartition.GetFixedWindowLimiter(Caller(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = UnlocksPerMinute,
                Window = TimeSpan.FromMinutes(1),
            })
        );
        options.AddPolicy(Chunks, context =>
            RateLimitPartition.GetConcurrencyLimiter(Caller(context), _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = 4,
                QueueLimit = 32,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            })
        );
        options.AddPolicy(Upload, context =>
            RateLimitPartition.GetConcurrencyLimiter(Caller(context), _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = 1,
                QueueLimit = 2,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            })
        );
    }

    /// <summary>The <see cref="Connections"/> limit of one caller (<see cref="Caller"/>).</summary>
    internal static RateLimitPartition<string> ConnectionsPartition(string caller) =>
        RateLimitPartition.GetConcurrencyLimiter(caller, _ => new ConcurrencyLimiterOptions
        {
            PermitLimit = ConnectionConcurrency,
            QueueLimit = ConnectionQueue,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        });

    /// <summary>
    /// The account when signed in (wherever it connects from), else the address (<see cref="AddressKeys"/>).
    /// </summary>
    internal static string Caller(HttpContext context) =>
        context.User.UserId() is { } user ? $"user:{user}" : $"address:{AddressKeys.Of(context)}";
}
