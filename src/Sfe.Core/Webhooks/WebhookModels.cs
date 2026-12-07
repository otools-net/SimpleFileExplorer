using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>A webhook as its page shows it: never its secret.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Name">Its name.</param>
/// <param name="Url">The address called.</param>
/// <param name="Events">The events it tells (<see cref="WebhookEvents"/>).</param>
/// <param name="Enabled">Messages are sent.</param>
/// <param name="Created">When it was made.</param>
/// <param name="CreatedBy">The name of the account that made it; null once that account is deleted.</param>
/// <param name="TurnedOffByFailures">When SFE turned it off after failed attempts; null when it didn't.</param>
/// <param name="LastAttempt">When the last attempt ended; null before the first.</param>
/// <param name="LastStatus">The HTTP status of the last answer; null when none came.</param>
/// <param name="LastError">Why the last attempt failed; null when it was delivered.</param>
public sealed record WebhookInfo(
    int Id,
    string Name,
    string Url,
    IReadOnlyList<string> Events,
    bool Enabled,
    DateTimeOffset Created,
    string? CreatedBy,
    DateTimeOffset? TurnedOffByFailures,
    DateTimeOffset? LastAttempt,
    int? LastStatus,
    string? LastError
);

/// <summary>What a webhook is made or changed with.</summary>
/// <param name="Name">Its name (the address's host when empty).</param>
/// <param name="Url">The address to call.</param>
/// <param name="Events">The events to tell (<see cref="WebhookEvents.All"/>), at least one.</param>
/// <param name="Enabled">Messages are sent.</param>
public sealed record WebhookInput(string? Name, string? Url, IReadOnlyList<string>? Events, bool Enabled);

/// <summary>A webhook just made, with its secret: shown this once.</summary>
/// <param name="Webhook">The webhook.</param>
/// <param name="Secret">Its signing secret (<c>whsec_…</c>).</param>
public sealed record WebhookCreated(WebhookInfo Webhook, string Secret);

/// <summary>A message of a webhook as its page lists it: not its body.</summary>
/// <param name="Id">Its number.</param>
/// <param name="MessageId">The id sent in <c>webhook-id</c>.</param>
/// <param name="Event">The event.</param>
/// <param name="State">Waiting, delivered or failed.</param>
/// <param name="Created">When it was queued.</param>
/// <param name="Attempts">Attempts made.</param>
/// <param name="NextAttempt">When the next attempt is due, while it waits.</param>
/// <param name="LastAttempt">When the last attempt ended.</param>
/// <param name="Status">The HTTP status of the last answer.</param>
/// <param name="DurationMs">How long the last attempt took, in milliseconds.</param>
/// <param name="Error">Why the last attempt failed.</param>
public sealed record WebhookDeliveryInfo(
    long Id,
    string MessageId,
    string Event,
    WebhookDeliveryState State,
    DateTimeOffset Created,
    int Attempts,
    DateTimeOffset? NextAttempt,
    DateTimeOffset? LastAttempt,
    int? Status,
    int? DurationMs,
    string? Error
);

/// <summary>How one attempt ended (<see cref="WebhookSender"/>).</summary>
/// <param name="Verdict">What follows.</param>
/// <param name="Status">The HTTP status of the answer; null when none came.</param>
/// <param name="DurationMs">How long it took.</param>
/// <param name="Error">Why it failed, in a sentence; null when delivered.</param>
public sealed record WebhookAttempt(WebhookVerdict Verdict, int? Status, int DurationMs, string? Error);

/// <summary>What follows an attempt.</summary>
public enum WebhookVerdict
{
    /// <summary>Delivered (a 2xx answer).</summary>
    Delivered,

    /// <summary>Failed for now: tried again later (no answer, 5xx, 408, 429).</summary>
    Retry,

    /// <summary>Refused by the receiver or by the server's rules: not tried again (other 4xx, a redirect).</summary>
    GiveUp,

    /// <summary>The receiver says the address is gone for good (410): the webhook is turned off.</summary>
    Gone,
}
