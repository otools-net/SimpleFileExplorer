namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A link given to an external player (audit B9): its token carries this row's id, so the link can be listed and
/// revoked one by one. Rows past their expiry are swept (<c>ShareLinkStore.SweepAsync</c>).
/// </summary>
public sealed class ShareLink
{
    public long Id { get; set; }

    /// <summary>Who made it; null for a visitor without an account.</summary>
    public int? UserId { get; set; }

    public int TenantId { get; set; }

    /// <summary>Relative to the library root, '/' separated.</summary>
    public string Path { get; set; } = string.Empty;

    public DateTime Created { get; set; }
    public DateTime Expires { get; set; }

    /// <summary>When it was revoked; null while it works.</summary>
    public DateTime? Revoked { get; set; }
}
