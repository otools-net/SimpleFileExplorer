using static Otools.Net.Sfe.Core.Access.RightBuilders;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// The rights of tags, the index, duplicates and moved files, and trickplay: a part of <see cref="RightCatalog.All"/>,
/// in its order.
/// </summary>
internal static class IndexRights
{
    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        Tenant(
            Rights.ViewTags,
            true,
            Everyone,
            R,
            Readable,
            "Tags",
            "See tags",
            "See the tags of files, the tag list and the tag sidebar."
        ),
        Tenant(
            Rights.AssignTags,
            false,
            Members,
            W,
            Readable,
            "Tags",
            "Tag files",
            "Add tags to files and remove them, also on whole folders and searches."
        ),
        Tenant(
            Rights.ManageTags,
            false,
            Administrators,
            W,
            null,
            "Tags",
            "Manage tags",
            "Create, rename, colour and delete tags, and clear the tag history."
        ),
        Tenant(
            Rights.FolderDefaultTags,
            false,
            Members,
            W,
            Readable,
            "Tags",
            "Set folders' default tags",
            "Give folders tags that every file put into them or their sub-folders gets, whether it is scanned, "
                + "created, uploaded, copied or moved there.",
            since: 12
        ),
        Tenant(
            Rights.Scan,
            false,
            Administrators,
            W,
            Readable,
            "Index",
            "Scan",
            "Start and stop scans of the space's library."
        ),
        Tenant(
            Rights.RemoveFromIndex,
            false,
            Administrators,
            W,
            Readable,
            "Index",
            "Remove folders from the index",
            "Forget a folder's files and tags, and keep scans out of it."
        ),
        Tenant(
            Rights.ExcludeFolders,
            false,
            Administrators,
            W,
            Readable,
            "Index",
            "Exclude folders",
            "Keep folders out of scans, trickplay or thumbnails for the whole space. What is already indexed or made "
                + "stays.",
            since: 10
        ),
        Tenant(
            Rights.Duplicates,
            false,
            Administrators,
            R,
            Readable,
            "Duplicates & moves",
            "See duplicates",
            "List files with the same content."
        ),
        Tenant(
            Rights.RemoveDuplicates,
            false,
            Administrators,
            W,
            Writable,
            "Duplicates & moves",
            "Remove duplicates",
            "Remove a copy of a duplicate file, to the trash unless set otherwise. Its tags go to the copy kept."
        ),
        Tenant(
            Rights.SimilarVideos,
            false,
            Administrators,
            R,
            Readable,
            "Duplicates & moves",
            "Find similar videos",
            "Compare videos and list those that look alike."
        ),
        Tenant(
            Rights.MissingFiles,
            false,
            Administrators,
            W,
            Readable,
            "Duplicates & moves",
            "Find moved files",
            "List tagged files that are no longer found, and relink or forget them."
        ),
        Tenant(
            Rights.ManageTrickplay,
            false,
            Administrators,
            W,
            null,
            "Media",
            "Manage trickplay",
            "See the trickplay activity and start making trickplay."
        ),
    ];
}
