namespace Otools.Net.Sfe.Core.Access.Quotas;

/// <summary>When the home folders that changed are counted again (agents/docs/features/quotas.md).</summary>
/// <param name="Quiet">Counted once no change came for this long…</param>
/// <param name="MaxWait">…or this long after the first change, whatever comes.</param>
/// <param name="Reload">The accounts, homes and limits of a space read again at least this often.</param>
public sealed record QuotaTimings(TimeSpan Quiet, TimeSpan MaxWait, TimeSpan Reload)
{
    /// <summary>2 seconds of quiet, 30 seconds at most, accounts read again every minute.</summary>
    public static readonly QuotaTimings Default = new(
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(1)
    );
}
