namespace Otools.Net.Sfe.Core.Files.Quotas;

/// <summary>
/// The storage limits of the accounts' home folders (agents/docs/features/quotas.md), kept for the whole server by
/// <see cref="Access.Quotas.StorageQuotas"/> and asked by each space's <see cref="SpaceQuotas"/>. Paths are
/// root-relative.
/// </summary>
public interface IQuotaBook
{
    /// <summary>The home folders with a limit that hold <paramref name="path"/> (or are it), with their use.</summary>
    ValueTask<IReadOnlyList<QuotaRoom>> LimitsAtAsync(int tenantId, string path, CancellationToken cancellationToken);

    /// <summary>
    /// <paramref name="bytes"/> were written at <paramref name="path"/> (less when negative): counted for the home
    /// folders holding it until their next count from the index.
    /// </summary>
    void Wrote(int tenantId, string path, long bytes);

    /// <summary>
    /// The folder <paramref name="folder"/> changed: the home folders it touches are counted again soon.
    /// </summary>
    void Changed(int tenantId, string folder);
}
