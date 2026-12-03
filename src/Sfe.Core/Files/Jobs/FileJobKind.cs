namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>What a file job does.</summary>
public enum FileJobKind
{
    /// <summary>Files and folders moved into a folder.</summary>
    Move,

    /// <summary>Files and folders copied into a folder.</summary>
    Copy,

    /// <summary>An archive's entries written into a folder (agents/docs/features/archive-extraction.md).</summary>
    Extract,

    /// <summary>Files and folders written into one zip in a folder (agents/docs/features/compression.md).</summary>
    Compress,
}
