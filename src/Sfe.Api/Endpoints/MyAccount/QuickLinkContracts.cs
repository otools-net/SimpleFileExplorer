using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>A quick link of the sidebar: a folder, a file, or a saved search (<c>query</c> set).</summary>
/// <param name="Path">Relative to the library root; empty for the root. The folder searched for a search link.</param>
/// <param name="Name">
/// The folder's or file's name (the library's name for the root); the name the user gave a search link.
/// </param>
/// <param name="Kind">
/// What it was when added: <c>directory</c>, or the kind of file by its extension. A search link is a
/// <c>directory</c> (the folder it searches), so that clients that don't know search links open that folder.
/// </param>
/// <param name="Extension">A file's extension, lower case without its dot; null for a folder.</param>
/// <param name="Exists">Still there: false once it was moved, renamed or deleted.</param>
/// <param name="Id">The link's id: it names a link to move, rename or remove.</param>
/// <param name="Query">
/// The search a search link runs in <c>path</c>, as typed; null for a link to a folder or file.
/// </param>
/// <param name="Order">
/// The order a search link lists its matches in; null for the search's default order (by folder).
/// </param>
public sealed record QuickLinkView(
    string Path,
    string Name,
    ItemKind Kind,
    string? Extension,
    bool Exists,
    int Id,
    string? Query = null,
    ListingOrder? Order = null
);

/// <param name="Paths">Folders and files to add, relative to the library root, in order.</param>
/// <param name="Position">
/// Where they go: before the link at this place (0-based) of the list. Links already in the list move there. Without
/// it, new links go at the end and the others stay where they are.
/// </param>
/// <param name="Ids">Links of the list (of any kind, search links too) to move to <c>position</c>, by their id.</param>
public sealed record QuickLinkAdd(IReadOnlyList<string>? Paths, int? Position, IReadOnlyList<int>? Ids = null);

/// <param name="Name">The name shown in the quick links, at most 100 characters.</param>
/// <param name="Query">The search, as typed in the search box.</param>
/// <param name="Path">
/// The folder searched, relative to the library root; empty or missing for the whole library.
/// </param>
/// <param name="Sort">
/// The order of the matches: path, name, modified, size, type, duration or resolution; missing for the search's
/// default (path).
/// </param>
/// <param name="Descending">Largest, latest or last first.</param>
/// <param name="Position">Where the link goes in the list (0-based); missing for the end.</param>
public sealed record QuickLinkSearchAdd(
    string? Name,
    string? Query,
    string? Path = null,
    string? Sort = null,
    bool Descending = false,
    int? Position = null
);

/// <param name="Name">The new name of the search link, at most 100 characters.</param>
public sealed record QuickLinkRename(string? Name);
