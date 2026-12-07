namespace Otools.Net.Sfe.Core.Search.Suggestions;

/// <summary>One suggestion for the word being typed in the search box.</summary>
/// <param name="Kind">What it completes.</param>
/// <param name="Text">
/// The term that replaces the word typed, quoted where it holds a space or a comma, with the word's leading <c>-</c>
/// kept; for a folder, its name.
/// </param>
/// <param name="Label">What the list shows: the tag's name, the artist, the folder's name, the term.</param>
/// <param name="Path">A folder's path in the library (for <see cref="SuggestionKind.Folder"/> only).</param>
public sealed record SearchSuggestion(SuggestionKind Kind, string Text, string Label, string? Path = null);
