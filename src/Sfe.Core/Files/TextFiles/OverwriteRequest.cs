namespace Otools.Net.Sfe.Core.Files.TextFiles;

/// <summary>
/// How a file is saved over
/// (<see cref="FileContent.OverwriteAsync(string, Stream, OverwriteRequest, CancellationToken)"/>).
/// </summary>
/// <param name="IfMatch">The version the file must still be (<c>*</c>: whatever is there).</param>
/// <param name="Session">The editing session: its first save keeps the previous version in the trash.</param>
/// <param name="KeepPrevious">The previous version is kept at all (off in a space that deletes for good).</param>
/// <param name="Actor">Who saves.</param>
public sealed record OverwriteRequest(string IfMatch, string Session, bool KeepPrevious, FileActor Actor);
