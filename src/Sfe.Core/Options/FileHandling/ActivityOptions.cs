namespace Otools.Net.Sfe.Core.Options.FileHandling;

/// <summary>The space's activity (agents/docs/features/activity.md): whether it is kept, and for how long.</summary>
public sealed class ActivityOptions
{
    /// <summary>
    /// What is added, moved, renamed, deleted and tagged in the space is kept for its Activity page. Off, nothing new
    /// is kept and the page stays empty; what was kept goes with age.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Days a line of the activity is kept; 0 = until the space holds too many (the newest stay).</summary>
    public int RetentionDays { get; set; } = 90;
}
