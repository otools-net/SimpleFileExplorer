using static Otools.Net.Sfe.Core.Access.RightSets.RightBuilders;

namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// The rights of browsing, viewing and changing the library's files: a part of <see cref="RightCatalog.All"/>, in its
/// order.
/// </summary>
internal static class LibraryRights
{
    /// <summary>
    /// The revision giving the file management rights to the Administrators group of existing spaces.
    /// </summary>
    private const int AdministratorsChangeFiles = 28;

    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        Tenant(
            Rights.Browse,
            new(Everyone, R, Readable, GuestAllowed: true),
            new("Library", "Browse and search", "List folders, search the index and see how a scan is going.")
        ),
        Tenant(
            Rights.ViewFiles,
            new(Everyone, R, Readable, GuestAllowed: true),
            new(
                "Library",
                "View and play files",
                "Open pictures, play videos and audio, and see thumbnails and previews along the timeline."
            )
        ),
        Tenant(
            Rights.Download,
            new(Members, R, Readable, GuestAllowed: true),
            new("Library", "Download files", "Save files to your device.")
        ),
        Tenant(
            Rights.ExternalPlayer,
            new(Members, R, Readable, GuestAllowed: true),
            new(
                "Library",
                "Open in an external player",
                "Get a link that opens a file in an app such as VLC without signing in, for a limited time."
            )
        ),
        Tenant(
            Rights.CopyPaths,
            new(Administrators, R, Readable),
            new("Library", "Copy full paths", "See and copy where files are on the server's disk.")
        ),
        Tenant(
            Rights.EditImages,
            new(Members, W, Writable),
            new(
                "Library",
                "Edit pictures",
                "Edit pictures and save the result as a new file, or over the original where you may also replace "
                    + "files."
            ),
            since: 1
        ),
        Tenant(
            Rights.Stream,
            new(Members, R, Readable, GuestAllowed: true),
            new(
                "Library",
                "Play videos converted by the server",
                "Play videos the browser can't play as they are: the server converts them with ffmpeg while they play, "
                    + "which keeps its processor busy."
            ),
            since: 2
        ),
        // Not for guests: it names the space's accounts, and a guest account is often shared by several people.
        Tenant(
            Rights.ViewActivity,
            new(Members, R, Readable),
            new(
                "Library",
                "See the activity",
                "See what was added, moved, renamed, deleted and tagged in the folders you can see, and who did it."
            ),
            since: 26
        ),
        // Not for guests: a shared marker is written for everyone in the space.
        Tenant(
            Rights.ShareMarkers,
            new(Members, W, Readable),
            new(
                "Library",
                "Mark moments in videos for everyone",
                "Add, rename and remove the markers of a video that everyone who can see the video sees. Your own "
                    + "markers need the right to remember what you watched."
            ),
            since: 27
        ),
        // File management: the Administrators group only (owner, 2026-12-07). Added at revisions 5 to 14 for no
        // group; revision 28 gives them to the Administrators group of the spaces created before.
        Tenant(
            Rights.CreateFolders,
            new(Administrators, W, Writable),
            new("File management", "Create folders", "Create new folders in the library."),
            since: AdministratorsChangeFiles
        ),
        Tenant(
            Rights.RenameFiles,
            new(Administrators, W, Writable),
            new(
                "File management",
                "Rename",
                "Rename files and folders. A folder's tags, folder rules and quick links follow it."
            ),
            since: AdministratorsChangeFiles
        ),
        Tenant(
            Rights.DeleteFiles,
            new(Administrators, W, Writable),
            new(
                "File management",
                "Move to trash and restore",
                "Move files and folders to the space's trash, and restore what you deleted or what is in folders you "
                    + "may change."
            ),
            since: AdministratorsChangeFiles
        ),
        Tenant(
            Rights.DeletePermanently,
            new(Administrators, W, Writable),
            new(
                "File management",
                "Delete permanently",
                "Delete files and folders for good, without the trash, and empty the trash."
            ),
            since: AdministratorsChangeFiles
        ),
        Tenant(
            Rights.MoveFiles,
            new(Administrators, W, Writable),
            new(
                "File management",
                "Move",
                "Move files and folders to other folders. Their tags, folder rules and quick links follow them."
            ),
            since: AdministratorsChangeFiles
        ),
        Tenant(
            Rights.CopyFiles,
            new(Administrators, W, Writable),
            new(
                "File management",
                "Copy",
                "Copy files and folders into folders you may change. Only what you may see is copied."
            ),
            since: AdministratorsChangeFiles
        ),
        Tenant(
            Rights.UploadFiles,
            new(Administrators, W, Writable),
            new("File management", "Upload", "Upload files and folders from your device into folders you may change."),
            since: AdministratorsChangeFiles
        ),
        Tenant(
            Rights.CreateFiles,
            new(Administrators, W, Writable),
            new(
                "File management",
                "Create files",
                "Create new empty files in the library, and save copies of text files."
            ),
            since: AdministratorsChangeFiles
        ),
        Tenant(
            Rights.ExtractFiles,
            new(Administrators, W, Writable),
            new(
                "File management",
                "Extract archives",
                "Extract zip, 7z, rar and tar archives, whole or only some entries, into folders you may change."
            ),
            since: AdministratorsChangeFiles
        ),
        Tenant(
            Rights.CompressFiles,
            new(Administrators, W, Writable),
            new(
                "File management",
                "Compress",
                "Compress files and folders you may download into a zip, with a password if you want one, saved in a "
                    + "folder you may change."
            ),
            since: AdministratorsChangeFiles
        ),
    ];
}
