namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// When a file counts as watched, and how often a report is written (agents/docs/features/watched-and-resume.md).
/// </summary>
public static class PlaybackRules
{
    /// <summary>A file stopped this close to its end (in seconds) counts as watched: the credits of a film.</summary>
    public const double EndSeconds = 30;

    /// <summary>A file stopped within this share of its length from the end counts as watched too.</summary>
    public const double EndShare = 0.05;

    /// <summary>
    /// Reports of one file by one account closer together than this are not written (the player reports about every
    /// 15 seconds, and when it pauses or is left): unless they change whether it is finished.
    /// </summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Stopped near its end: within <see cref="EndSeconds"/> or <see cref="EndShare"/> of it, whichever is longer,
    /// and past its middle (a 20-second clip isn't watched at its start). Never without a length.
    /// </summary>
    public static bool IsFinished(double position, double? duration)
    {
        if (duration is not { } length || length <= 0)
            return false;
        var nearEnd = length - position <= Math.Max(EndSeconds, length * EndShare);
        return nearEnd && position >= length / 2;
    }
}
