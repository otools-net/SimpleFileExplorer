namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>Whether the name on the local network is announced, and why not.</summary>
public enum LocalNameState
{
    /// <summary>The setting is off (the default).</summary>
    Off,

    /// <summary>The name configured is not a single DNS label.</summary>
    InvalidName,

    /// <summary>SFE runs in a container: its cards are the container's, and multicast rarely leaves it.</summary>
    Container,

    /// <summary>A Local server answers this computer only: other devices would find a closed door.</summary>
    LocalMode,

    /// <summary>SFE listens on no private address of this computer (only localhost, or another kind of address).
    /// </summary>
    NoLocalNetwork,

    /// <summary>Checking that no other device uses the name (probing, a second or so).</summary>
    Starting,

    /// <summary>Announced: devices of the local network find SFE at its name.</summary>
    Announced,

    /// <summary>Another device answers for the name: SFE keeps quiet.</summary>
    Conflict,

    /// <summary>The mDNS port could not be opened, or the responder stopped on an error.</summary>
    Failed,
}
