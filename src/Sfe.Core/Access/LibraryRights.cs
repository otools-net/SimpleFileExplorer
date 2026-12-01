using static Otools.Net.Sfe.Core.Access.RightBuilders;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// The rights of browsing, viewing and changing the library's files: a part of <see cref="RightCatalog.All"/>, in its
/// order.
/// </summary>
internal static class LibraryRights
{
    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        Tenant(
            Rights.Browse,
            true,
            Everyone,
            R,
            Readable,
            "Library",
            "Browse and search",
            "List folders, search the index and see how a scan is going."
        ),
        Tenant(
            Rights.ViewFiles,
            true,
            Everyone,
            R,
            Readable,
            "Library",
            "View and play files",
            "Open pictures, play videos and audio, and see thumbnails and previews along the timeline."
        ),
        Tenant(Rights.Download, true, Members, R, Readable, "Library", "Download files", "Save files to your device."),
        Tenant(
            Rights.ExternalPlayer,
            true,
            Members,
            R,
            Readable,
            "Library",
            "Open in an external player",
            "Get a link that opens a file in an app such as VLC without signing in, for a limited time."
        ),
        Tenant(
            Rights.CopyPaths,
            false,
            Administrators,
            R,
            Readable,
            "Library",
            "Copy full paths",
            "See and copy where files are on the server's disk."
        ),
        Tenant(
            Rights.EditImages,
            false,
            Members,
            W,
            Writable,
            "Library",
            "Edit pictures",
            "Edit pictures and save the result as a new file, or over the original where you may also replace "
                + "files.",
            since: 1
        ),
        Tenant(
            Rights.Stream,
            true,
            Members,
            R,
            Readable,
            "Library",
            "Play videos converted by the server",
            "Play videos the browser can't play as they are: the server converts them with ffmpeg while they play, "
                + "which keeps its processor busy.",
            since: 2
        ),
        // File management: nobody gets these by upgrade or by default.
        Tenant(
            Rights.CreateFolders,
            false,
            [],
            W,
            Writable,
            "File management",
            "Create folders",
            "Create new folders in the library.",
            since: 5
        ),
        Tenant(
            Rights.RenameFiles,
            false,
            [],
            W,
            Writable,
            "File management",
            "Rename",
            "Rename files and folders. A folder's tags, folder rules and quick links follow it.",
            since: 5
        ),
        Tenant(
            Rights.DeleteFiles,
            false,
            [],
            W,
            Writable,
            "File management",
            "Move to trash and restore",
            "Move files and folders to the space's trash, and restore what you deleted or what is in folders you may "
                + "change.",
            since: 6
        ),
        Tenant(
            Rights.DeletePermanently,
            false,
            [],
            W,
            Writable,
            "File management",
            "Delete permanently",
            "Delete files and folders for good, without the trash, and empty the trash.",
            since: 6
        ),
        Tenant(
            Rights.MoveFiles,
            false,
            [],
            W,
            Writable,
            "File management",
            "Move",
            "Move files and folders to other folders. Their tags, folder rules and quick links follow them.",
            since: 7
        ),
        Tenant(
            Rights.CopyFiles,
            false,
            [],
            W,
            Writable,
            "File management",
            "Copy",
            "Copy files and folders into folders you may change. Only what you may see is copied.",
            since: 7
        ),
        Tenant(
            Rights.UploadFiles,
            false,
            [],
            W,
            Writable,
            "File management",
            "Upload",
            "Upload files and folders from your device into folders you may change.",
            since: 8
        ),
        Tenant(
            Rights.CreateFiles,
            false,
            [],
            W,
            Writable,
            "File management",
            "Create files",
            "Create new empty files in the library, and save copies of text files.",
            since: 9
        ),
        Tenant(
            Rights.ExtractFiles,
            false,
            [],
            W,
            Writable,
            "File management",
            "Extract archives",
            "Extract zip, 7z, rar and tar archives, whole or only some entries, into folders you may change.",
            since: 13
        ),
        Tenant(
            Rights.CompressFiles,
            false,
            [],
            W,
            Writable,
            "File management",
            "Compress",
            "Compress files and folders you may download into a zip, with a password if you want one, saved in a "
                + "folder you may change.",
            since: 14
        ),
    ];
}
