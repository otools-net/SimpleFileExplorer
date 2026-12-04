using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Access.PersonalPlaces;

/// <summary>What a search link of the quick links holds (agents/docs/features/quick-links.md).</summary>
/// <param name="Name">The name the user gave it.</param>
/// <param name="Query">The search, as typed.</param>
/// <param name="Order">The order its matches are listed in; null for the search's default (by folder).</param>
public sealed record SavedSearch(string Name, string Query, ListingOrder? Order);
