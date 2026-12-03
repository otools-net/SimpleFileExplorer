using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Core.Files.ChunkedUploads;

/// <summary>What a chunk did: the upload as it is now, or why it was refused.</summary>
/// <param name="Status">Taken, or why not.</param>
/// <param name="Upload">The upload as it is now; null when it is not there any more.</param>
/// <param name="Message">Why the chunk was refused, for the person.</param>
/// <param name="Damaged">The chunk's bytes didn't match its digest (<see cref="ChunkDigest"/>): send it again.</param>
public sealed record UploadChunkResult(
    FileOperationStatus Status,
    UploadInfo? Upload,
    string? Message = null,
    bool Damaged = false
);
