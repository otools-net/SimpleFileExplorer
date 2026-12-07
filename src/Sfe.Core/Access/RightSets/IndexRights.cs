using static Otools.Net.Sfe.Core.Access.RightSets.RightBuilders;

namespace Otools.Net.Sfe.Core.Access.RightSets;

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
            new(Everyone, R, Readable, GuestAllowed: true),
            new("Tags", "See tags", "See the tags of files, the tag list and the tag sidebar.")
        ),
        Tenant(
            Rights.AssignTags,
            new(Members, W, Readable),
            new("Tags", "Tag files", "Add tags to files and remove them, also on whole folders and searches.")
        ),
        Tenant(
            Rights.RateFiles,
            new(Members, W, Readable),
            new(
                "Tags",
                "Rate files",
                "Give files a rating of one to five stars. A file has one rating, which everyone in the space sees."
            ),
            since: 20
        ),
        Tenant(
            Rights.DescribeFiles,
            new(Members, W, Readable),
            new(
                "Tags",
                "Describe files",
                "Write, change and remove the description of files. A file has one description, which everyone who "
                    + "can see the file can read."
            ),
            since: 25
        ),
        // Not for guests: a collection belongs to an account, and a guest account is often shared by several people.
        Tenant(
            Rights.EditCollections,
            new(Members, W, Readable),
            new(
                "Tags",
                "Make collections",
                "Put files into collections of your own, in the order you choose, and share a collection with "
                    + "everyone in the space. Each person sees only the files that they may see."
            ),
            since: 24
        ),
        Tenant(
            Rights.ManageTags,
            new(Administrators, W),
            new("Tags", "Manage tags", "Create, rename, colour and delete tags, and clear the tag history.")
        ),
        Tenant(
            Rights.FolderDefaultTags,
            new(Members, W, Readable),
            new(
                "Tags",
                "Set folders' default tags",
                "Give folders tags that every file put into them or their sub-folders gets, whether it is scanned, "
                    + "created, uploaded, copied or moved there."
            ),
            since: 12
        ),
        Tenant(
            Rights.Scan,
            new(Administrators, W, Readable),
            new("Index", "Scan", "Start and stop scans of the space's library.")
        ),
        Tenant(
            Rights.RemoveFromIndex,
            new(Administrators, W, Readable),
            new("Index", "Remove folders from the index", "Forget a folder's files and tags, and keep scans out of it.")
        ),
        Tenant(
            Rights.ExcludeFolders,
            new(Administrators, W, Readable),
            new(
                "Index",
                "Exclude folders",
                "Keep folders out of scans, trickplay or thumbnails for the whole space. What is already indexed or "
                    + "made stays."
            ),
            since: 10
        ),
        Tenant(
            Rights.Duplicates,
            new(Administrators, R, Readable),
            new("Duplicates & moves", "See duplicates", "List files with the same content.")
        ),
        Tenant(
            Rights.RemoveDuplicates,
            new(Administrators, W, Writable),
            new(
                "Duplicates & moves",
                "Remove duplicates",
                "Remove a copy of a duplicate file, to the trash unless set otherwise. Its tags go to the copy kept."
            )
        ),
        Tenant(
            Rights.SimilarVideos,
            new(Administrators, R, Readable),
            new(
                "Duplicates & moves",
                "Find similar videos and pictures",
                "Compare the videos and the pictures, and list those that look alike."
            )
        ),
        Tenant(
            Rights.MissingFiles,
            new(Administrators, W, Readable),
            new(
                "Duplicates & moves",
                "Find moved files",
                "List the files with tags, a rating or favourites that are no longer found, and relink or forget them."
            )
        ),
        Tenant(
            Rights.ManageTrickplay,
            new(Administrators, W),
            new("Media", "Manage trickplay", "See the trickplay activity and start making trickplay.")
        ),
    ];
}
