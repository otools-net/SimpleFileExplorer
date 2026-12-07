namespace Otools.Net.Sfe.Core.Search.Suggestions;

/// <summary>What a suggestion of the search box completes (<see cref="SearchSuggestion"/>).</summary>
public enum SuggestionKind
{
    /// <summary>The name of a term (<c>taken:</c>, <c>artist:</c>, <c>special:untagged</c>).</summary>
    Term,

    /// <summary>
    /// A value of the term being typed (<c>type:video</c>, <c>artist:"Nina Simone"</c>, <c>e:jpg</c>).
    /// </summary>
    Value,

    /// <summary>A tag, as a <c>t:</c> term.</summary>
    Tag,

    /// <summary>A folder whose name starts with the text: opened rather than searched.</summary>
    Folder,
}
