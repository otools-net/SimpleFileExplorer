namespace Otools.Net.Sfe.Api.Endpoints.FileRating;

/// <summary>Gives a file a rating, the same for everyone in the space, or takes it away.</summary>
/// <param name="Path">The file, relative to the library root.</param>
/// <param name="Rating">1 to 5 stars, or 0 to take the rating away.</param>
public sealed record RatingInput(string? Path, int? Rating = null);

/// <summary>Gives several files the same rating, or takes it away (a selection).</summary>
/// <param name="Paths">The files, relative to the library root.</param>
/// <param name="Rating">1 to 5 stars, or 0 to take the rating away.</param>
public sealed record RatingsInput(IReadOnlyList<string>? Paths, int? Rating = null);
