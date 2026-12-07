namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// An account's storage in a space (agents/docs/features/quotas.md): the limit an administrator gave it, and the bytes
/// its home folder held when last counted from the space's index. Only accounts with a limit set or a home folder
/// counted have a row.
/// </summary>
public sealed class StorageQuota
{
    /// <summary>The account.</summary>
    public int UserId { get; set; }

    /// <summary>The space.</summary>
    public int TenantId { get; set; }

    /// <summary>
    /// The account's own limit in megabytes: null follows the space's default
    /// (<see cref="Tenant.DefaultQuotaMegabytes"/>), 0 is no limit whatever the default.
    /// </summary>
    public long? LimitMegabytes { get; set; }

    /// <summary>
    /// The bytes of the files the index had below <see cref="CountedPath"/>; null before the first count.
    /// </summary>
    public long? UsedBytes { get; set; }

    /// <summary>The home folder counted (root-relative): another home is counted again.</summary>
    public string? CountedPath { get; set; }

    /// <summary>When it was counted (UTC); null asks for a count again (an administrator's "Count again").</summary>
    public DateTime? CountedAt { get; set; }
}
