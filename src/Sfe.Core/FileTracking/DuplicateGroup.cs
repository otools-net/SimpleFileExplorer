using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <param name="Size">Each file's size, in bytes.</param>
/// <param name="Fingerprint">The files' fingerprint, <c>2:</c> + 32 hexadecimal digits (see
/// <see cref="Indexing.FileFingerprint"/>).</param>
/// <param name="Count">Files in the group; <paramref name="Files"/> lists at most
/// <see cref="DuplicateFinder.MaxFilesPerGroup"/>.</param>
/// <param name="WastedBytes">Space taken by all copies but one.</param>
/// <param name="Files">The files, at most <see cref="DuplicateFinder.MaxFilesPerGroup"/>.</param>
public sealed record DuplicateGroup(
    long Size,
    string Fingerprint,
    int Count,
    long WastedBytes,
    IReadOnlyList<LibraryItem> Files
);
