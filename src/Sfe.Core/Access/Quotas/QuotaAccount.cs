namespace Otools.Net.Sfe.Core.Access.Quotas;

/// <summary>
/// An account of a space as the storage limits see it: its home folder, its limit, the last count of the folder and
/// what SFE wrote there since (agents/docs/features/quotas.md). Changed under the <see cref="QuotaLedger"/>'s lock.
/// </summary>
internal sealed class QuotaAccount
{
    public required int UserId { get; init; }

    public required string UserName { get; init; }

    public string? DisplayName { get; init; }

    /// <summary>Its home folder in the space (root-relative); null when it has none.</summary>
    public string? Home { get; set; }

    /// <summary>Its own limit in megabytes: null follows the space's default, 0 is none.</summary>
    public long? OwnLimitMegabytes { get; set; }

    /// <summary>The limit that applies, in bytes; null when none does.</summary>
    public long? LimitBytes { get; set; }

    /// <summary>The bytes of <see cref="CountedPath"/> at the last count.</summary>
    public long? CountedBytes { get; set; }

    public string? CountedPath { get; set; }

    public DateTime? CountedAt { get; set; }

    /// <summary>The ledger's number of the count above (<see cref="QuotaLedger.CountsDone"/>); 0 when read.</summary>
    public long CountNumber { get; set; }

    /// <summary>What SFE wrote into the home folder since the count began (less when negative).</summary>
    public long Added { get; set; }

    /// <summary>When the first change not counted yet came; null when none waits.</summary>
    public DateTimeOffset? DirtySince { get; set; }

    /// <summary>When the last change not counted yet came.</summary>
    public DateTimeOffset LastChange { get; set; }

    /// <summary>
    /// A folder above the home folder changed: counted again only when the home folder went away (moved or deleted).
    /// </summary>
    public bool OnlyIfGone { get; set; }

    /// <summary>The count is of another folder than the home folder, or was asked again: it is due at once.</summary>
    public bool NeedsCount => Home is not null && (CountedAt is null || !SamePath(CountedPath, Home));

    /// <summary>
    /// What the home folder holds as far as SFE knows: the count when it is of this folder, and the writes since.
    /// </summary>
    public long UsedBytes => (SamePath(CountedPath, Home) ? CountedBytes ?? 0 : 0) + Added;

    private static bool SamePath(string? a, string? b) =>
        a is not null && b is not null && Paths.LibraryPaths.PathComparer.Equals(a, b);
}
