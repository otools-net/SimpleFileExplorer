namespace Otools.Net.Sfe.Core.Marking;

/// <summary>Where a player is in a file of the library, as it reports it while it plays and when it stops.</summary>
/// <param name="Path">The file, relative to the library.</param>
/// <param name="Position">Where it is, in seconds from the start.</param>
/// <param name="Duration">The file's length in seconds, when the player knows it.</param>
/// <param name="Ended">It played the file to its end.</param>
public sealed record PlaybackReport(string Path, double Position, double? Duration = null, bool Ended = false);

/// <summary>Marks files of the library as watched (played to the end) or not, for one account.</summary>
/// <param name="Paths">The files, relative to the library.</param>
/// <param name="Watched">True marks them as watched; false forgets how far they were played.</param>
public sealed record WatchedChange(IReadOnlyList<string> Paths, bool Watched);

/// <summary>How far an account played a file, after a report or a change.</summary>
/// <param name="Path">The file, relative to the library.</param>
/// <param name="Position">Where it stopped, in seconds; 0 when never played or marked as watched.</param>
/// <param name="Duration">Its length in seconds, when known.</param>
/// <param name="Finished">Played to the end, or marked as watched.</param>
public sealed record PlaybackView(string Path, double Position, double? Duration, bool Finished);

/// <summary>How far the asking account played a listed file (<c>playback</c> on listings and searches).</summary>
/// <param name="Position">Where it stopped, in seconds.</param>
/// <param name="Duration">Its length in seconds, when known.</param>
/// <param name="Finished">Played to the end, or marked as watched.</param>
public sealed record PlaybackSummary(double Position, double? Duration, bool Finished);
