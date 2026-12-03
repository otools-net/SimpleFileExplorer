namespace Otools.Net.Sfe.Core.Files.PropertyReads;

/// <summary>A count of a folder's contents or a file's checksum, as its progress shows it.</summary>
/// <param name="Id">The job, as its progress is asked for.</param>
/// <param name="Kind">A count or a checksum.</param>
/// <param name="Path">The file or folder (root-relative).</param>
/// <param name="Algorithm">The checksum's algorithm; null for a count.</param>
/// <param name="Done">The job has ended (done, failed or stopped).</param>
/// <param name="Files">Files counted so far.</param>
/// <param name="Folders">Folders counted so far.</param>
/// <param name="Bytes">Counted (a count), or read so far (a checksum).</param>
/// <param name="Total">The file's size, for a checksum's progress.</param>
/// <param name="LeftOut">Links not followed and folders that couldn't be read, while counting.</param>
/// <param name="Capped">The count stopped at <see cref="PropertyJobs.MaxCountedEntries"/>: the folder holds
/// more.</param>
/// <param name="Checksum">The checksum, in lowercase hex, once done.</param>
/// <param name="Error">Why the job failed, for the person; null otherwise.</param>
public sealed record PropertyJobView(
    string Id,
    PropertyJobKind Kind,
    string Path,
    ChecksumAlgorithm? Algorithm,
    bool Done,
    long Files,
    long Folders,
    long Bytes,
    long? Total,
    long LeftOut,
    bool Capped,
    string? Checksum,
    string? Error
);
