namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A file of a library an account opened lately (the dashboard's Recent files): the last
/// <see cref="Access.RecentFileService.MaxFiles"/> per account and library, by path. One that went away stays, shown as
/// missing, until newer ones push it out.
/// </summary>
public sealed class RecentFile
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int TenantId { get; set; }

    /// <summary>Relative to the library root, '/' separated.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>When it was last opened (UTC).</summary>
    public DateTime OpenedAt { get; set; }
}
