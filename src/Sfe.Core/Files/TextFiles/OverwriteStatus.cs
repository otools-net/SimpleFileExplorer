namespace Otools.Net.Sfe.Core.Files.TextFiles;

/// <summary>How saving over a file ended.</summary>
public enum OverwriteStatus
{
    /// <summary>Saved.</summary>
    Done,

    /// <summary>The file is not there any more.</summary>
    NotFound,

    /// <summary>Its content is not the version the editor started from (changed elsewhere meanwhile).</summary>
    Changed,

    /// <summary>A link (symbolic link, junction): saving would replace the link, not what it leads to.</summary>
    IsLink,

    /// <summary>Marked read-only on the disk.</summary>
    ReadOnly,

    /// <summary>A scan runs over its folder: try again once it has finished.</summary>
    ScanRunning,

    /// <summary>The disk refused (in use, no write access, the previous version couldn't be kept).</summary>
    Failed,

    /// <summary>
    /// What the new content adds would pass the storage limit of the home folder holding the file
    /// (agents/docs/features/quotas.md).
    /// </summary>
    OverQuota,
}
