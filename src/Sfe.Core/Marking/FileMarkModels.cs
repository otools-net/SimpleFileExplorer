namespace Otools.Net.Sfe.Core.Marking;

/// <summary>A change to an account's marks of one or more files of the library.</summary>
/// <param name="Paths">The files, relative to the library.</param>
/// <param name="Favourite">True adds them to the favourites, false takes them out; null leaves them as they
/// are.</param>
/// <param name="Rating">1 to 5 stars, 0 takes the rating away; null leaves it as it is.</param>
public sealed record FileMarkChange(IReadOnlyList<string> Paths, bool? Favourite = null, int? Rating = null);

/// <summary>What an account thinks of a file after a change.</summary>
/// <param name="Path">The file, relative to the library.</param>
/// <param name="Favourite">One of the account's favourites.</param>
/// <param name="Rating">1 to 5 stars; null when not rated.</param>
public sealed record FileMarkView(string Path, bool Favourite, int? Rating);

/// <summary>What <see cref="FileMarkService.SetAsync"/> did, or why it did nothing.</summary>
/// <param name="Files">The marks of each file after the change; null when refused.</param>
/// <param name="Errors">Why it was refused, by field; null when done.</param>
public sealed record FileMarkResult(
    IReadOnlyList<FileMarkView>? Files,
    IReadOnlyDictionary<string, string[]>? Errors = null
);
