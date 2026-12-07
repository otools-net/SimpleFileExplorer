namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// One message of a webhook (agents/docs/features/webhooks.md): waiting, delivered or given up. Its id travels in the
/// <c>webhook-id</c> header (the same on every attempt), so a receiver can drop a message it already took. Only the
/// last ones of each webhook are kept.
/// </summary>
public sealed class WebhookDelivery
{
    /// <summary>Longest <see cref="Body"/> (the payloads stay well under it).</summary>
    public const int MaxBodyLength = 16_000;

    /// <summary>Its number.</summary>
    public long Id { get; set; }

    /// <summary>The webhook.</summary>
    public int WebhookId { get; set; }

    /// <summary>The message's id, sent on every attempt (<c>msg_</c> and 26 random characters).</summary>
    public string MessageId { get; set; } = string.Empty;

    /// <summary>The event (<see cref="Webhooks.WebhookEvents"/>).</summary>
    public string Event { get; set; } = string.Empty;

    /// <summary>The JSON sent.</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>Where it stands.</summary>
    public WebhookDeliveryState State { get; set; }

    /// <summary>When it was queued (UTC).</summary>
    public DateTime Created { get; set; }

    /// <summary>Attempts made.</summary>
    public int Attempts { get; set; }

    /// <summary>When the next attempt is due (UTC); null once it is no longer waiting.</summary>
    public DateTime? NextAttempt { get; set; }

    /// <summary>When the last attempt ended (UTC).</summary>
    public DateTime? LastAttempt { get; set; }

    /// <summary>The HTTP status of the last answer; null when none came.</summary>
    public int? Status { get; set; }

    /// <summary>How long the last attempt took, in milliseconds.</summary>
    public int? DurationMs { get; set; }

    /// <summary>Why the last attempt failed, in a sentence.</summary>
    public string? Error { get; set; }
}
