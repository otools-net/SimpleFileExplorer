namespace Otools.Net.Sfe.Core.Activity;

/// <summary>A page of the activity as the reader may see it.</summary>
/// <param name="Items">The lines kept, newest first.</param>
/// <param name="Next">Where the next page starts; null at the end.</param>
public sealed record ActivityPage<T>(IReadOnlyList<T> Items, string? Next);
