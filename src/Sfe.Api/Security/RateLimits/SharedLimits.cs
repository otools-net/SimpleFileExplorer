using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Otools.Net.Sfe.Api.Security.RateLimits;

/// <summary>
/// The limits of the routes of public shares (agents/docs/features/public-shares.md, §4), counted per network address
/// (<see cref="AddressKeys"/>) and never per account: a signed-in visitor is counted as anyone else from that address.
/// The limits per share (files, previews and zips at once) are <see cref="ShareGates"/>'; wrong tokens and passwords
/// count in <see cref="SignInSteps.SignInThrottle"/>.
/// </summary>
public static class SharedLimits
{
    /// <summary>Shares opened per minute and address.</summary>
    public const string Open = "share-open";

    /// <summary>Files and previews of shares: requests of one address at once, the next ones queued.</summary>
    public const string Media = "share-media";

    /// <summary>Shares one address may open per minute.</summary>
    public const int OpensPerMinute = 30;

    /// <summary>Files and previews one address asks for at once.</summary>
    public const int MediaConcurrency = RequestLimits.MediaConcurrency;

    /// <summary>Files and previews one address may queue.</summary>
    public const int MediaQueue = RequestLimits.MediaQueue;

    /// <summary>Files and previews of one share sent at once, whoever asks.</summary>
    public const int MediaPerShare = 24;

    /// <summary>Zips one address downloads at once.</summary>
    public const int ZipsPerAddress = 2;

    /// <summary>Zips of one share downloaded at once, whoever asks.</summary>
    public const int ZipsPerShare = 4;

    /// <summary>How long a request for a file waits for its share's turn before it is refused.</summary>
    public static readonly TimeSpan MediaWait = TimeSpan.FromSeconds(30);

    /// <summary>Adds the limits per address to <paramref name="options"/>.</summary>
    public static void AddPolicies(RateLimiterOptions options)
    {
        options.AddPolicy(Open, context =>
            RateLimitPartition.GetFixedWindowLimiter(AddressKeys.Of(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = OpensPerMinute,
                Window = TimeSpan.FromMinutes(1),
            })
        );
        options.AddPolicy(Media, context =>
            RateLimitPartition.GetConcurrencyLimiter(AddressKeys.Of(context), _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = MediaConcurrency,
                QueueLimit = MediaQueue,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            })
        );
    }
}
