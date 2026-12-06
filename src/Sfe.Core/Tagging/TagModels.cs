namespace Otools.Net.Sfe.Core.Tagging;

/// <summary>What a tag chip needs.</summary>
/// <param name="Id">The tag's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="DisplayName">Name followed by the disambiguation parent, e.g. "Freddy (FNAF)".</param>
/// <param name="Color">Slug of a <see cref="TagColors"/> entry; null for the uncolored default.</param>
/// <param name="IsCategory">Tags inheriting from it are grouped under it.</param>
/// <param name="IsHidden">Files with it are left out of search results unless the search asks for it.</param>
public sealed record TagSummary(int Id, string Name, string DisplayName, string? Color, bool IsCategory, bool IsHidden);

/// <summary>A tag with all it holds, as the tag editor shows it.</summary>
/// <param name="Id">The tag's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Shorthand">Short name, searchable like the name; null when it has none.</param>
/// <param name="DisplayName">Name followed by the disambiguation parent, e.g. "Freddy (FNAF)".</param>
/// <param name="Color">Slug of a <see cref="TagColors"/> entry; null for the uncolored default.</param>
/// <param name="IsCategory">Tags inheriting from it are grouped under it.</param>
/// <param name="IsHidden">Files with it are left out of search results unless the search asks for it.</param>
/// <param name="IsBuiltIn">One of the <see cref="BuiltInTags"/>: it can't be deleted.</param>
/// <param name="DisambiguationId">The parent shown after its name; null when none is.</param>
/// <param name="Aliases">Other names it is found by.</param>
/// <param name="Parents">The tags it inherits from directly.</param>
/// <param name="FileCount">Files tagged with it directly (those the asker sees).</param>
public sealed record TagDetails(
    int Id,
    string Name,
    string? Shorthand,
    string DisplayName,
    string? Color,
    bool IsCategory,
    bool IsHidden,
    bool IsBuiltIn,
    int? DisambiguationId,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<TagSummary> Parents,
    int FileCount
);

/// <summary>Values of a new or edited tag.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Shorthand">Short name, searchable like the name; null or empty for none.</param>
/// <param name="Color">Slug of a <see cref="TagColors"/> entry; null for the uncolored default.</param>
/// <param name="IsCategory">Tags inheriting from it are grouped under it.</param>
/// <param name="IsHidden">Files with it are left out of search results unless the search asks for it.</param>
/// <param name="DisambiguationId">Must be one of <paramref name="ParentIds"/>.</param>
/// <param name="Aliases">Other names it is found by; null for none.</param>
/// <param name="ParentIds">The tags it inherits from; null for none.</param>
public sealed record TagInput(
    string Name,
    string? Shorthand = null,
    string? Color = null,
    bool IsCategory = false,
    bool IsHidden = false,
    int? DisambiguationId = null,
    IReadOnlyList<string>? Aliases = null,
    IReadOnlyList<int>? ParentIds = null
);

/// <summary>The tags a text finds (<see cref="TagService.SearchAsync"/>).</summary>
/// <param name="Matches">Tags whose name, shorthand or alias contains the text, best matches first.</param>
/// <param name="Descendants">Tags inheriting from a match (they are found by a search for the match too).</param>
public sealed record TagSearchResults(IReadOnlyList<TagDetails> Matches, IReadOnlyList<TagDetails> Descendants);

/// <summary>A file's tags under one category.</summary>
/// <param name="Category">Category tag the group is named after; null for the default "Tags" group.</param>
/// <param name="Tags">The tags of the group, by name.</param>
public sealed record TagGroup(TagSummary? Category, IReadOnlyList<TagSummary> Tags);

/// <summary>The tags of one file.</summary>
/// <param name="Path">The file, relative to the library root.</param>
/// <param name="Tags">Tags set on the file (not the ones it inherits through parents).</param>
/// <param name="Groups">The same tags grouped by category, like TagStudio's inspector.</param>
public sealed record FileTags(string Path, IReadOnlyList<TagSummary> Tags, IReadOnlyList<TagGroup> Groups);

/// <summary>Tags to add and remove on files listed one by one.</summary>
/// <param name="Paths">Files, relative to the library root.</param>
/// <param name="Add">Tags to set on each of them; null for none.</param>
/// <param name="Remove">Tags to take off each of them; null for none.</param>
public sealed record FileTagChange(
    IReadOnlyList<string> Paths,
    IReadOnlyList<int>? Add = null,
    IReadOnlyList<int>? Remove = null
);

/// <summary>What a <see cref="FileTagChange"/> did.</summary>
/// <param name="Added">Tags set on files that didn't have them.</param>
/// <param name="Removed">Tags taken off files that had them.</param>
/// <param name="Files">The tags of each file after the change.</param>
public sealed record FileTagChangeResult(int Added, int Removed, IReadOnlyList<FileTags> Files);

/// <summary>A tag and how much it is used.</summary>
/// <param name="Tag">The tag.</param>
/// <param name="FileCount">Files tagged with it directly.</param>
public sealed record TagUsage(TagSummary Tag, int FileCount);

/// <summary>Tag lists of the client's sidebar.</summary>
/// <param name="Popular">Tags on the most files.</param>
/// <param name="Searched">Tags most recently named by a search.</param>
/// <param name="Viewed">Tags of the most recently viewed files.</param>
/// <param name="Lucky">Random tags in none of the other lists.</param>
/// <param name="HistoryEnabled">Searched and viewed tags are recorded (when off, those lists are empty).</param>
/// <param name="ShowPopular">The "Most popular" list is shown (a setting; off, the list is empty).</param>
/// <param name="ShowSearched">The "Last searched" list is shown (a setting; off, the list is empty).</param>
/// <param name="ShowLucky">The "I feel lucky" list is shown (a setting; off, the list is empty).</param>
public sealed record TagSidebar(
    IReadOnlyList<TagUsage> Popular,
    IReadOnlyList<TagUsage> Searched,
    IReadOnlyList<TagUsage> Viewed,
    IReadOnlyList<TagUsage> Lucky,
    bool HistoryEnabled,
    bool ShowPopular,
    bool ShowSearched,
    bool ShowLucky
);

/// <summary>How a tag's creation or change went.</summary>
public enum TagEditStatus
{
    /// <summary>Saved.</summary>
    Ok,

    /// <summary>No tag has the id given.</summary>
    NotFound,

    /// <summary>A value was refused (<see cref="TagEditResult.Errors"/>).</summary>
    Invalid,
}

/// <summary>The answer to a tag's creation or change.</summary>
/// <param name="Status">How it went.</param>
/// <param name="Tag">The tag as saved, when it was.</param>
/// <param name="Errors">The message of each value refused, by field, when <see cref="TagEditStatus.Invalid"/>.</param>
public sealed record TagEditResult(
    TagEditStatus Status,
    TagDetails? Tag = null,
    IDictionary<string, string[]>? Errors = null
)
{
    /// <summary>No tag has the id given.</summary>
    public static TagEditResult NotFound { get; } = new(TagEditStatus.NotFound);

    /// <summary>One value refused, with its message.</summary>
    public static TagEditResult Invalid(string field, string message) =>
        new(TagEditStatus.Invalid, Errors: new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>How a tag's deletion went.</summary>
public enum TagDeleteStatus
{
    /// <summary>Deleted.</summary>
    Deleted,

    /// <summary>No tag has the id given.</summary>
    NotFound,

    /// <summary>One of the <see cref="BuiltInTags"/>, which can't be deleted.</summary>
    BuiltIn,
}

/// <summary>Files tagged together without listing them: those of a folder, or the matches of a search.</summary>
/// <param name="Path">The folder, relative to the library root; for a search, the folder searched in.</param>
/// <param name="Recursive">A folder's sub-folders are included (a search always looks in them).</param>
/// <param name="Query">The search; null or blank for the files of the folder.</param>
public sealed record TagScope(string? Path, bool Recursive = false, string? Query = null)
{
    /// <summary>The scope is the matches of a search, not a folder's files.</summary>
    public bool IsSearch => !string.IsNullOrWhiteSpace(Query);

    /// <summary>
    /// Whose favourites the search's <c>fav:</c> reads: the asker's, set by the server, never taken from a request;
    /// null: nobody's.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int? Account { get; init; }

    /// <summary>
    /// Whose playback the search's <c>watched:</c> reads: the asker's, set by the server, never taken from a request;
    /// null: nobody's.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int? PlaybackAccount { get; init; }
}

/// <summary>The tags of the files of a <see cref="TagScope"/>.</summary>
/// <param name="Scope">The scope as understood: path normalised, <c>Recursive</c> false for a search.</param>
/// <param name="Files">Indexed files of the scope.</param>
/// <param name="Tags">Tags set on at least one of them, with the number of files having each; most common
/// first.</param>
public sealed record ScopeTags(TagScope Scope, int Files, IReadOnlyList<TagUsage> Tags);

/// <summary>Tags to add and remove on every file of a <see cref="TagScope"/>.</summary>
/// <param name="Path">The folder, relative to the library root; for a search, the folder searched in.</param>
/// <param name="Recursive">A folder's sub-folders are included (a search always looks in them).</param>
/// <param name="Query">The search; null or blank for the files of the folder.</param>
/// <param name="Add">Tags to set on every file; null for none.</param>
/// <param name="Remove">Tags to take off every file; null for none.</param>
public sealed record ScopeTagChange(
    string? Path,
    bool Recursive = false,
    string? Query = null,
    IReadOnlyList<int>? Add = null,
    IReadOnlyList<int>? Remove = null
);

/// <summary>What a <see cref="ScopeTagChange"/> did.</summary>
/// <param name="Scope">The scope as understood (<see cref="ScopeTags.Scope"/>).</param>
/// <param name="Files">Files of the scope (all were given the added tags).</param>
/// <param name="Added">Tags set on files that didn't have them.</param>
/// <param name="Removed">Tags taken off files that had them.</param>
public sealed record ScopeTagChangeResult(TagScope Scope, int Files, int Added, int Removed);

/// <summary>How a change of a scope's tags went.</summary>
public enum ScopeTagStatus
{
    /// <summary>Done.</summary>
    Ok,

    /// <summary>The scope's folder is not a folder of the library.</summary>
    NotFound,

    /// <summary>A value was refused (<see cref="ScopeTagOutcome.Errors"/>).</summary>
    Invalid,

    /// <summary>A folder can't be indexed (to be tagged) while a scan runs.</summary>
    ScanRunning,
}

/// <summary>The answer to a change of a scope's tags.</summary>
/// <param name="Status">How it went.</param>
/// <param name="Result">What it did, when it was done.</param>
/// <param name="Errors">The message of each value refused, by field, when <see cref="ScopeTagStatus.Invalid"/>.</param>
public sealed record ScopeTagOutcome(
    ScopeTagStatus Status,
    ScopeTagChangeResult? Result = null,
    IDictionary<string, string[]>? Errors = null
)
{
    /// <summary>The scope's folder is not a folder of the library.</summary>
    public static ScopeTagOutcome NotFound { get; } = new(ScopeTagStatus.NotFound);

    /// <summary>One value refused, with its message.</summary>
    public static ScopeTagOutcome Invalid(string field, string message) =>
        new(ScopeTagStatus.Invalid, Errors: new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>Default tags to add to a folder and remove from it (<see cref="FolderDefaultTags"/>).</summary>
/// <param name="Path">The folder, relative to the library root.</param>
/// <param name="Add">Default tags to set on it; null for none.</param>
/// <param name="Remove">Default tags to take off it; null for none.</param>
/// <param name="AddToFiles">Also give the added tags to the files already in the folder and its sub-folders.</param>
/// <param name="RemoveFromFiles">Also take the removed tags off the files already in the folder and its
/// sub-folders.</param>
public sealed record FolderDefaultTagsChange(
    string? Path,
    IReadOnlyList<int>? Add = null,
    IReadOnlyList<int>? Remove = null,
    bool AddToFiles = false,
    bool RemoveFromFiles = false
);

/// <summary>What a <see cref="FolderDefaultTagsChange"/> did.</summary>
/// <param name="Defaults">The folder's default tags after the change.</param>
/// <param name="Files">What changed on the files already there; null when that wasn't asked.</param>
public sealed record FolderDefaultTagsResult(FolderDefaults Defaults, ScopeTagChangeResult? Files);
