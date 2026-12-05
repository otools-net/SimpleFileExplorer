namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>Adds a file to the account's favourites, or takes it out.</summary>
/// <param name="Path">The file, relative to the library root.</param>
/// <param name="Favourite">True adds it to the account's favourites, false takes it out.</param>
public sealed record FavouriteInput(string? Path, bool? Favourite = null);

/// <summary>Adds several files to the account's favourites, or takes them out (a selection).</summary>
/// <param name="Paths">The files, relative to the library root.</param>
/// <param name="Favourite">True adds them to the account's favourites, false takes them out.</param>
public sealed record FavouritesInput(IReadOnlyList<string>? Paths, bool? Favourite = null);
