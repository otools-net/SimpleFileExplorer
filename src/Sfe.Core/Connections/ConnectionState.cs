namespace Otools.Net.Sfe.Core.Connections;

/// <summary>Whether a connection's storage can be opened now.</summary>
public enum ConnectionState
{
    /// <summary>Signed in: the storage can be opened.</summary>
    Ready,

    /// <summary>
    /// The provider no longer accepts the sign-in (revoked there, expired, keys lost with a restored backup): someone
    /// who manages the connection signs in again; its groups and rules stay.
    /// </summary>
    NeedsReconnecting,
}
