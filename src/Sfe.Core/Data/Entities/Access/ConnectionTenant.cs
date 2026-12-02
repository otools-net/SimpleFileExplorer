namespace Otools.Net.Sfe.Core.Data;

/// <summary>A library a server-level <see cref="Connection"/> is offered to (those not offered to all).</summary>
public sealed class ConnectionTenant
{
    /// <summary>The connection offered.</summary>
    public int ConnectionId { get; set; }

    /// <summary>The connection, when loaded.</summary>
    public Connection? Connection { get; set; }

    /// <summary>The library it is offered to.</summary>
    public int TenantId { get; set; }
}
