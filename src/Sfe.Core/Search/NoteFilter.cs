namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// A term of the files' descriptions (agents/docs/features/descriptions.md): <c>desc:beach</c> or
/// <c>desc:"by the sea"</c> (text within the description, case ignored), <c>desc:yes</c> (files with a description) and
/// <c>desc:no</c> (files without). A quoted <c>desc:"yes"</c> looks for the word.
/// </summary>
/// <param name="Described">True: files with a description (holding <see cref="Text"/> when it is set); false: files
/// without one.</param>
/// <param name="Text">The text looked for, without its quotes; null for <c>desc:yes</c> and <c>desc:no</c>.</param>
public sealed record NoteFilter(bool Described, string? Text = null)
{
    /// <summary>The term's prefix.</summary>
    public const string Prefix = "desc:";

    /// <summary>The token is a <c>desc:</c> term, well-formed or not.</summary>
    public static bool IsNoteTerm(string token) => token.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads a <c>desc:</c> term (the prefix included).</summary>
    /// <returns>false when the token is not one, or holds nothing to look for (<c>desc:</c>, <c>desc:""</c>).</returns>
    public static bool TryParse(string token, out NoteFilter filter)
    {
        filter = null!;
        if (!IsNoteTerm(token))
            return false;
        var value = token[Prefix.Length..];
        var quoted = value.Contains(SearchQuery.Quote);
        var text = value.Replace(SearchQuery.Quote.ToString(), string.Empty).Trim();
        if (text.Length == 0)
            return false;
        filter =
            quoted ? new NoteFilter(true, text)
            : text.Equals("yes", StringComparison.OrdinalIgnoreCase) ? new NoteFilter(true)
            : text.Equals("no", StringComparison.OrdinalIgnoreCase) ? new NoteFilter(false)
            : new NoteFilter(true, text);
        return true;
    }
}
