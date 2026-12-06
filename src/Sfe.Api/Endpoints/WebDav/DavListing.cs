using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The entries of a folder for a PROPFIND of depth 1, read from the disk as they come (never from the index, which
/// may lag the disk; never sorted). Hidden items are always listed, whatever <c>Sfe:ShowHiddenItems</c> says: sync
/// tools must see what they wrote. Never listed: SFE's work folder, items being written, what folder rules hide, and
/// Finder's own files when the space throws them away;
/// a folder shown only on the way to what is below lists only those ways, without reading the folder.
/// </summary>
public static class DavListing
{
    private static readonly EnumerationOptions Everything = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        AttributesToSkip = 0,
    };

    /// <summary>The entries of <paramref name="folder"/> that the request may see, as hrefs below its own.</summary>
    public static IEnumerable<DavEntry> Children(DavSpace space, DavPlace folder, string folderHref)
    {
        var filter = BrowseEndpoints.FolderListing(space.State, space.Paths, folder.Relative)?.Filter;
        var full = folder.Info.FullName;
        var children = filter?.Only is { } only ? Named(full, only, filter) : Read(space.Browser, full, filter);
        var discarded = space.Options.WebDav.MacMetadata == MacMetadata.Discard;
        return children
            .Where(info => !discarded || !DavMacFiles.IsMetadata(info.Name))
            .Select(info =>
                DavEntry.Of(
                    DavHrefs.Child(folderHref, info.Name, info is DirectoryInfo),
                    info,
                    folder.Relative.Length == 0 ? info.Name : $"{folder.Relative}/{info.Name}"
                )
            );
    }

    /// <summary>Every entry of the folder, but those left out.</summary>
    private static IEnumerable<FileSystemInfo> Read(LibraryBrowser browser, string full, ListingFilter? filter) =>
        new DirectoryInfo(full)
            .EnumerateFileSystemInfos("*", Everything)
            .Where(info =>
                filter?.Shows(info.Name) != false
                && !DavPlaces.IsBeingWritten(info.Name)
                // Null for the work folder at the top, and for what isn't in the space.
                && browser.ToItem(info) is not null
            );

    /// <summary>The entries named (a folder on the way to what is below), those that exist.</summary>
    private static IEnumerable<FileSystemInfo> Named(string full, IReadOnlySet<string> only, ListingFilter filter)
    {
        foreach (var name in only.Where(filter.Shows).Order(StringComparer.Ordinal))
        {
            var path = Path.Combine(full, name);
            if (DavPlaces.IsBeingWritten(name))
                continue;
            if (Directory.Exists(path))
                yield return new DirectoryInfo(path);
            else if (File.Exists(path))
                yield return new FileInfo(path);
        }
    }
}
