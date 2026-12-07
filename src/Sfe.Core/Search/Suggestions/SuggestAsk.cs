using Otools.Net.Sfe.Core.Access.FolderPolicies;

namespace Otools.Net.Sfe.Core.Search.Suggestions;

/// <summary>What the search box asks suggestions for (<see cref="SearchSuggestionService.SuggestAsync"/>).</summary>
public sealed record SuggestAsk
{
    /// <summary>The word being typed (one term: <c>ta</c>, <c>t:hol</c>, <c>-artist:ni</c>).</summary>
    public string? Text { get; init; }

    /// <summary>
    /// The folder searched, relative to the library; null or empty: all. Folders and values come from it.
    /// </summary>
    public string? Folder { get; init; }

    /// <summary>Where the asker may see files (folder rules); null = everywhere.</summary>
    public PathFilter? Visible { get; init; }

    /// <summary>Whether tags are suggested (the asker may see them).</summary>
    public bool Tags { get; init; }
}
