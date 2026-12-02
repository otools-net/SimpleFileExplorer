namespace Otools.Net.Sfe.Core.Trickplay;

/// <summary>Where the trickplay job is.</summary>
public enum TrickplayState
{
    /// <summary>Turned off in the settings.</summary>
    Disabled,

    /// <summary>Turned on, but ffmpeg can't be found.</summary>
    Unavailable,

    /// <summary>On, and nothing to do now.</summary>
    Idle,

    /// <summary>Videos are being processed.</summary>
    Running,
}
