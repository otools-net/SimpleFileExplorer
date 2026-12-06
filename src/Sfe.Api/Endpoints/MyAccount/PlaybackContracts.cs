namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>Where the player is in a file of the library.</summary>
/// <param name="Path">The file, relative to the library root.</param>
/// <param name="Position">Where it is, in seconds from the start (0 or more).</param>
/// <param name="Duration">The file's length in seconds, when the player knows it; else the index's is used.</param>
/// <param name="Ended">True when it played the file to its end.</param>
public sealed record PlaybackInput(string? Path, double? Position, double? Duration = null, bool? Ended = null);

/// <summary>Marks files as watched, or as not watched (a selection).</summary>
/// <param name="Paths">The files, relative to the library root.</param>
/// <param name="Watched">True marks them as watched; false forgets how far they were played.</param>
public sealed record WatchedInput(IReadOnlyList<string>? Paths, bool? Watched = null);
