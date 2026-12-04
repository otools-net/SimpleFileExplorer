namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>A change to the account's marks of one file.</summary>
/// <param name="Path">The file, relative to the library root.</param>
/// <param name="Favourite">True adds it to the account's favourites, false takes it out; left out: unchanged.</param>
/// <param name="Rating">1 to 5 stars, 0 for none; left out: unchanged.</param>
public sealed record FileMarkInput(string? Path, bool? Favourite = null, int? Rating = null);

/// <summary>The same change to the account's marks of several files (a selection).</summary>
/// <param name="Paths">The files, relative to the library root.</param>
/// <param name="Favourite">True adds them to the account's favourites, false takes them out; left out:
/// unchanged.</param>
/// <param name="Rating">1 to 5 stars, 0 for none; left out: unchanged.</param>
public sealed record FileMarksInput(IReadOnlyList<string>? Paths, bool? Favourite = null, int? Rating = null);
