namespace Otools.Net.Sfe.Core.Library;

/// <summary>A folder of the folder tree: one child of the folder opened.</summary>
/// <param name="Name">The folder's name.</param>
/// <param name="Path">The folder, relative to the library root.</param>
/// <param name="HasChildren">
/// Whether it holds folders of its own: true or false when known, null when finding out would have read too much (a
/// folder of many files whose first entries are files, and the index doesn't know it): show it as one that may open.
/// </param>
public sealed record SubFolder(string Name, string Path, bool? HasChildren);

/// <summary>A page of a folder's sub-folders, in name order.</summary>
/// <param name="Path">The folder, relative to the library root; empty for the root.</param>
/// <param name="Items">Its sub-folders, from the one after <c>after</c>.</param>
/// <param name="Total">How many sub-folders the folder has, those the asker sees.</param>
/// <param name="Next">The value to pass as <c>after</c> for the next page; null on the last page.</param>
public sealed record SubFolderPage(string Path, IReadOnlyList<SubFolder> Items, int Total, string? Next);
