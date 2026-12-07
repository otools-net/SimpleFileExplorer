using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>A playlist file of the library, its entries in their order.</summary>
/// <param name="Path">The playlist.</param>
/// <param name="Entries">Its entries, the ones that can't be played too (shown with their text).</param>
/// <param name="Truncated">The playlist has more entries than are answered.</param>
public sealed record PlaylistView(string Path, IReadOnlyList<PlaylistEntry> Entries, bool Truncated);

/// <summary>One entry of a playlist.</summary>
/// <param name="Text">The entry as the playlist writes it (a path or an address).</param>
/// <param name="Title">The title of its <c>#EXTINF</c> line, when it has one.</param>
/// <param name="Duration">The seconds of its <c>#EXTINF</c> line, when given.</param>
/// <param name="State"><c>found</c>: a file of the library that the caller may open (<c>item</c>); <c>missing</c>:
/// a path to nothing the caller may open (not there, outside the library, or not allowed); <c>web</c>: a web
/// address, never followed.</param>
/// <param name="Item">The file, as listings show it (tags, duration, music tags); null unless found.</param>
public sealed record PlaylistEntry(string Text, string? Title, double? Duration, string State, LibraryItem? Item);
