namespace Otools.Net.Sfe.Core.Options.FileHandling;

/// <summary>
/// The space as a network drive (<c>Sfe:WebDav</c>, agents/docs/features/webdav-server.md): WebDAV clients reach it
/// at <c>/dav/{slug}/</c> with an access token. A setting of each space, with a default and a lock at the server's
/// level.
/// </summary>
public sealed class WebDavOptions
{
    /// <summary>
    /// WebDAV answers for the space (to accounts holding <c>files.webdav</c>, with an access token). Off: every
    /// <c>/dav</c> address of the space answers as missing.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// What happens to macOS Finder's own files (<c>._name</c>, <c>.DS_Store</c>) written through the network drive:
    /// thrown away (the default) or kept.
    /// </summary>
    public MacMetadata MacMetadata { get; set; } = MacMetadata.Discard;

    /// <summary>The longest <see cref="LockMinutes"/> may be: a day.</summary>
    public const int MaxLockMinutes = 1440;

    /// <summary>
    /// How long a WebDAV lock lasts at most, in minutes (1 to <see cref="MaxLockMinutes"/>): a client asking longer,
    /// or for ever, gets this; it refreshes the lock to keep it. A setting of the server: locks are held in its
    /// memory.
    /// </summary>
    public int LockMinutes { get; set; } = 60;
}
