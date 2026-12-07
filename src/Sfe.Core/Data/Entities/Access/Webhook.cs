namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A webhook of a space (agents/docs/features/webhooks.md): an address SFE calls with a signed JSON message when one
/// of its events happens there (files added, a scan or sync ended, a task failed). Its secret is kept under the
/// server's keys, never sent back. Removed with its space; the account that made it may go (its paths are then left
/// out of the messages).
/// </summary>
public sealed class Webhook
{
    /// <summary>Longest <see cref="Url"/>.</summary>
    public const int MaxUrlLength = 2000;

    /// <summary>Longest <see cref="Name"/>.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Longest <see cref="Events"/>.</summary>
    public const int MaxEventsLength = 400;

    /// <summary>Longest <see cref="LastError"/>.</summary>
    public const int MaxErrorLength = 400;

    /// <summary>Its number.</summary>
    public int Id { get; set; }

    /// <summary>The space whose events it tells.</summary>
    public int TenantId { get; set; }

    /// <summary>
    /// The account that made it: paths go in its messages only where this account sees them. Null once the account
    /// is deleted (no paths then).
    /// </summary>
    public int? CreatedBy { get; set; }

    /// <summary>A name to tell it apart in the list.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The address called (https, or http where the server may call its network).</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>The events it tells, comma separated (<see cref="Webhooks.WebhookEvents"/>).</summary>
    public string Events { get; set; } = string.Empty;

    /// <summary>The signing secret under the server's keys (as connections' credentials).</summary>
    public string SecretProtected { get; set; } = string.Empty;

    /// <summary>Messages are sent.</summary>
    public bool Enabled { get; set; }

    /// <summary>When it was made (UTC).</summary>
    public DateTime Created { get; set; }

    /// <summary>Attempts that failed in a row since the last one delivered: past a limit, it is turned off.</summary>
    public int FailuresInARow { get; set; }

    /// <summary>When SFE turned it off after failures (UTC); null when it didn't (or it was turned on again).</summary>
    public DateTime? TurnedOffByFailures { get; set; }

    /// <summary>When the last attempt ended (UTC); null before the first.</summary>
    public DateTime? LastAttempt { get; set; }

    /// <summary>The HTTP status of the last answer; null when none came (refused, timed out, unreachable).</summary>
    public int? LastStatus { get; set; }

    /// <summary>Why the last attempt failed, in a sentence; null when it was delivered.</summary>
    public string? LastError { get; set; }
}
