namespace Otools.Net.Sfe.Core.Notes;

/// <summary>A file's description as the routes answer it (agents/docs/features/descriptions.md).</summary>
/// <param name="Path">The file, relative to the library.</param>
/// <param name="Text">The description, in Markdown; null when the file has none.</param>
/// <param name="Author">
/// The name shown of the account that wrote it last; null when the file has no description, or when that account no
/// longer exists.
/// </param>
/// <param name="UpdatedAt">When it was written last; null when the file has no description.</param>
public sealed record FileNoteView(string Path, string? Text, string? Author, DateTimeOffset? UpdatedAt);
