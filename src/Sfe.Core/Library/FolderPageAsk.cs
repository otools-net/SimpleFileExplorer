namespace Otools.Net.Sfe.Core.Library;

/// <summary>A page of a folder asked of <see cref="LibraryBrowser"/>.</summary>
/// <param name="Path">The folder, relative to the library root; null or empty for the root.</param>
/// <param name="Offset">How many entries the page skips.</param>
/// <param name="Limit">How many entries it holds at most.</param>
/// <param name="Names">Only the entries whose name contains this text; null for all. Offsets and counts are those
/// of the entries left.</param>
public sealed record FolderPageAsk(string? Path, int Offset, int Limit, NameFilter? Names = null);
