namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>The pauses of probing and announcing (RFC 6762 §8.1, §8.3); none in the tests.</summary>
/// <param name="ProbeInterval">Between the three probes, and after the last: 250 ms.</param>
/// <param name="AnnounceInterval">Between the two announcements: one second.</param>
public sealed record MdnsTiming(TimeSpan ProbeInterval, TimeSpan AnnounceInterval)
{
    /// <summary>The RFC's pauses.</summary>
    public static readonly MdnsTiming Default = new(TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(1));
}
