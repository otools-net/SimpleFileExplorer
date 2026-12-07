namespace Otools.Net.Sfe.Core.Search.Suggestions;

/// <summary>
/// The word being typed in the search box, as the suggestions read it: <c>-t:"hol</c> is the lead <c>-</c>, the
/// term <c>tag:</c> typed as <c>t:</c> and the value <c>hol</c>; <c>holi</c> is a value alone.
/// </summary>
/// <param name="Lead">What comes before the term and stays: <c>-</c> (excluded), <c>*</c> (whole path), both.</param>
/// <param name="Prefix">The term's name as typed, with its colon; empty for a word alone.</param>
/// <param name="Term">The term named by <paramref name="Prefix"/>; null for a word alone.</param>
/// <param name="Value">What follows the term, or the word alone, without quotes.</param>
internal sealed record SuggestedWord(string Lead, string Prefix, SearchTermNames.Term? Term, string Value)
{
    /// <summary>The longest word suggestions are looked for.</summary>
    public const int MaxLength = 200;

    /// <summary>Whether the word follows a lead (<c>-</c>, <c>*</c>).</summary>
    public bool HasLead => Lead.Length > 0;

    /// <summary>The word in <paramref name="text"/>; null when it is empty or too long.</summary>
    public static SuggestedWord? Of(string? text)
    {
        text = text?.Trim() ?? string.Empty;
        // Two words are two terms, unless a quote keeps them in one (t:"science fi).
        var severalWords = text.Contains(SearchQuery.And) && !text.Contains(SearchQuery.Quote);
        if (text.Length is 0 or > MaxLength || severalWords)
            return null;
        var leadLength = text.TakeWhile(c => c is SearchQuery.Not or SearchQuery.FullPathMarker).Count();
        var lead = text[..leadLength];
        var body = text[leadLength..];
        var colon = body.IndexOf(':');
        if (colon > 0 && SearchTermNames.Of(body[..(colon + 1)]) is { } term)
            return new SuggestedWord(lead, body[..(colon + 1)], term, Unquote(body[(colon + 1)..]));
        return new SuggestedWord(lead, string.Empty, null, Unquote(body));
    }

    /// <summary>The term with <paramref name="value"/>, quoted when it holds a space or a comma.</summary>
    public string With(string value) => Lead + Prefix + Quoted(value);

    /// <summary><paramref name="value"/> in double quotes when it holds a space or a comma.</summary>
    public static string Quoted(string value)
    {
        value = value.Replace(SearchQuery.Quote.ToString(), string.Empty);
        return value.Contains(SearchQuery.And) || value.Contains(SearchQuery.Or)
            ? $"{SearchQuery.Quote}{value}{SearchQuery.Quote}"
            : value;
    }

    private static string Unquote(string value) => value.Replace(SearchQuery.Quote.ToString(), string.Empty);
}
