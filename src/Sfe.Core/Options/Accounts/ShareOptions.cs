namespace Otools.Net.Sfe.Core.Options.Accounts;

/// <summary>
/// Public shares (<c>Sfe:Shares</c>, agents/docs/features/public-shares.md): links that let people without an account
/// see files. Settings of each space, with defaults and locks at the server's level; they work in External mode only.
/// </summary>
public sealed class ShareOptions
{
    /// <summary>The highest <see cref="MaxDays"/> a setting may give, in days.</summary>
    public const int MaxDaysLimit = 3650;

    /// <summary>The highest <see cref="MaxItems"/> a setting may give.</summary>
    public const int MaxItemsLimit = 1000;

    /// <summary>The highest <see cref="MaxDropMegabytes"/> a setting may give (1 TB).</summary>
    public const int MaxDropLimit = 1024 * 1024;

    /// <summary>The default <see cref="MaxDropMegabytes"/> (10 GB).</summary>
    public const int DefaultMaxDrop = 10 * 1024;

    /// <summary>
    /// The space's accounts may share (with <c>files.share</c>). Off: no link is made or changed, and those made stop
    /// working until it is on again (they are kept).
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>Longest life of a link when it is made or changed, in days; 0 = a link may never expire.</summary>
    public int MaxDays { get; set; }

    /// <summary>Every new or changed link needs a password.</summary>
    public bool RequirePassword { get; set; }

    /// <summary>The most files and folders one link gives (a selection, a search's results).</summary>
    public int MaxItems { get; set; } = MaxItemsLimit;

    /// <summary>
    /// The most a drop link (guests only send files) may take in all, in megabytes, when it is made or changed;
    /// 0 = no maximum. A drop link always has its own total, chosen by its owner within this one.
    /// </summary>
    public int MaxDropMegabytes { get; set; } = DefaultMaxDrop;
}
