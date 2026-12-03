namespace Otools.Net.Sfe.Core.Data;

/// <summary>A right nobody gets in this library, whatever its groups grant (set by server administrators).</summary>
public sealed class TenantDisabledRight
{
    /// <summary>The library.</summary>
    public int TenantId { get; set; }

    /// <summary>The library, when loaded.</summary>
    public Tenant? Tenant { get; set; }

    /// <summary>The right's id (<see cref="Access.RightSets.RightCatalog"/>).</summary>
    public string Right { get; set; } = string.Empty;
}
