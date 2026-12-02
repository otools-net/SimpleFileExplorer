namespace Otools.Net.Sfe.Core.Access;

/// <summary>Space rights are granted to a space's groups; server rights belong to server administrators only.</summary>
public enum RightScope
{
    /// <summary>Granted to a space's groups.</summary>
    Tenant,

    /// <summary>Held by the server's administrators only.</summary>
    Server,
}
