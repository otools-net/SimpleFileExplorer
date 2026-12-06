namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// Whose own marks a search reads: the asker's favourites (<c>fav:</c>) and playback (<c>watched:</c>), each null when
/// it has no account or no right to it; then those terms read nobody's (<see cref="SearchMarkTerms"/>).
/// </summary>
/// <param name="Favourites">The account whose favourites <c>fav:</c> reads.</param>
/// <param name="Playback">The account whose playback <c>watched:</c> reads.</param>
public readonly record struct SearchAccounts(int? Favourites, int? Playback);
