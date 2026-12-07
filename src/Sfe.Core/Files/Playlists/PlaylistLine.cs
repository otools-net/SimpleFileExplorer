namespace Otools.Net.Sfe.Core.Files.Playlists;

/// <summary>One entry of an M3U playlist.</summary>
/// <param name="Location">The line as written: a path (relative or absolute), a <c>file:</c> URI or a web
/// address.</param>
/// <param name="Title">The title of its <c>#EXTINF</c> line ("Artist - Title"), when it has one.</param>
/// <param name="Duration">The seconds of its <c>#EXTINF</c> line, when given (not -1).</param>
public sealed record PlaylistLine(string Location, string? Title, double? Duration);
