namespace Otools.Net.Sfe.Api.Endpoints.FileNotes;

/// <summary>Writes the description of a file, or takes it away.</summary>
/// <param name="Path">The file, relative to the library root.</param>
/// <param name="Text">The description, in Markdown; a text that holds only spaces takes it away.</param>
public sealed record FileNoteInput(string? Path, string? Text = null);
