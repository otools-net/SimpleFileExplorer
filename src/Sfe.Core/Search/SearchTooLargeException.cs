namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// A search over <see cref="SearchQuery.MaxLength"/> characters or <see cref="SearchQuery.MaxTerms"/> terms: each term
/// is one more comparison of every file, so a query of hundreds would cost hundreds of searches (audit B14). The API
/// answers it 400 (<c>SearchProblems</c>).
/// </summary>
public sealed class SearchTooLargeException(string message) : Exception(message);
