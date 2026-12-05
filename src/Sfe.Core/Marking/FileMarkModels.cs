namespace Otools.Net.Sfe.Core.Marking;

/// <summary>Adds files of the library to an account's favourites, or takes them out.</summary>
/// <param name="Paths">The files, relative to the library.</param>
/// <param name="Favourite">True adds them to the favourites, false takes them out.</param>
public sealed record FavouriteChange(IReadOnlyList<string> Paths, bool Favourite);

/// <summary>Whether a file is one of an account's favourites, after a change.</summary>
/// <param name="Path">The file, relative to the library.</param>
/// <param name="Favourite">One of the account's favourites.</param>
public sealed record FavouriteView(string Path, bool Favourite);

/// <summary>Gives files of the library a rating, the same for everyone in the space, or takes it away.</summary>
/// <param name="Paths">The files, relative to the library.</param>
/// <param name="Rating">1 to 5 stars; 0 takes the rating away.</param>
public sealed record RatingChange(IReadOnlyList<string> Paths, int Rating);

/// <summary>The rating of a file after a change.</summary>
/// <param name="Path">The file, relative to the library.</param>
/// <param name="Rating">1 to 5 stars; null when not rated.</param>
public sealed record RatingView(string Path, int? Rating);

/// <summary>What a change of favourites or ratings did, or why it did nothing.</summary>
/// <param name="Files">Each file after the change; null when refused.</param>
/// <param name="Errors">Why it was refused, by field; null when done.</param>
/// <typeparam name="TView">What is said of each file.</typeparam>
public sealed record MarkResult<TView>(
    IReadOnlyList<TView>? Files,
    IReadOnlyDictionary<string, string[]>? Errors = null
);
