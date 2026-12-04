namespace Otools.Net.Sfe.Core.Access.PersonalPlaces;

/// <param name="Path">
/// Relative to the library root ('/' separated, empty for the root); the folder searched for a search link.
/// </param>
/// <param name="IsFolder">A folder, else a file (a search link searches a folder).</param>
public sealed record QuickLinkEntry(string Path, bool IsFolder)
{
    /// <summary>The link's id in the list; 0 for a link not saved yet.</summary>
    public int Id { get; init; }

    /// <summary>The search the link runs in <see cref="Path"/>; null for a link to a folder or file.</summary>
    public SavedSearch? Search { get; init; }
}
