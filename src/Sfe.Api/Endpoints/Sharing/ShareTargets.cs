using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What a new public share gives, checked for its owner now (agents/docs/features/public-shares.md): a file or folder
/// that exists, is not the library's root nor SFE's work folder, and that the account may view and share there
/// (folder rules included, where the path really leads too); or items, each checked the same way; or a search's
/// results now, frozen into items; or one of the account's own collections. Never more than the space's
/// <c>Shares:MaxItems</c> items (a collection is read at each request: its own cap holds).
/// </summary>
internal static class ShareTargets
{
    /// <summary>The share's target, or why it can't be made.</summary>
    public static async Task<ShareTarget> ResolveAsync(
        PublicShareInput input,
        ShareTargetContext context,
        CancellationToken cancellationToken
    )
    {
        var given =
            (input.Path is not null ? 1 : 0)
            + (input.Paths is not null ? 1 : 0)
            + (input.Query is not null ? 1 : 0)
            + (input.Collection is not null ? 1 : 0);
        if (given != 1)
        {
            return ShareTarget.Invalid(
                "Say what to share: one file or folder, a list of items, a search, or a collection."
            );
        }
        if (input.Collection is { } collection)
        {
            return input.UploadOnly
                ? ShareTarget.Invalid(DropFolderOnly)
                : await CollectionAsync(collection, context, cancellationToken);
        }

        if (input.UploadOnly)
            return input.Path is null ? ShareTarget.Invalid(DropFolderOnly) : Drop(input.Path, context);
        if (input.Path is not null)
            return One(input.Path, context);
        return input.Paths is not null
            ? Several(input.Paths, context)
            : await SearchedAsync(input.Query!, input.Folder, context, cancellationToken);
    }

    /// <summary>
    /// One of the account's collections (A3.3): only its owner may share it, private or shared with the space; a
    /// collection the account doesn't see is not found.
    /// </summary>
    private static async Task<ShareTarget> CollectionAsync(
        int id,
        ShareTargetContext context,
        CancellationToken cancellationToken
    )
    {
        var collection = await context.Services.Collections.GetAsync(id, cancellationToken);
        var userId = context.State.User?.Id;
        if (collection is null || !collection.IsSeenBy(userId))
            return ShareTarget.NotFound;
        return collection.OwnerId == userId
            ? new(PathVerdict.Allowed, PublicShareKind.Collection, CollectionId: collection.Id)
            : ShareTarget.Invalid("Only the person who made this collection can share it with a link.");
    }

    /// <summary>One file or folder.</summary>
    private static ShareTarget One(string path, ShareTargetContext context)
    {
        var (verdict, relative, isFolder) = Check(path, context);
        return verdict switch
        {
            PathVerdict.Allowed => new(
                PathVerdict.Allowed,
                isFolder ? PublicShareKind.Folder : PublicShareKind.File,
                relative
            ),
            PathVerdict.Forbidden => ShareTarget.Forbidden,
            _ => ShareTarget.NotFound,
        };
    }

    /// <summary>
    /// A folder that guests send files into: one the account may share, and upload into (folder rules included).
    /// </summary>
    private static ShareTarget Drop(string path, ShareTargetContext context)
    {
        var (verdict, relative, isFolder) = Check(path, context);
        if (verdict != PathVerdict.Allowed)
            return verdict == PathVerdict.Forbidden ? ShareTarget.Forbidden : ShareTarget.NotFound;
        if (!isFolder)
            return ShareTarget.Invalid(DropFolderOnly);
        return context.State.Check(context.Paths, relative, Rights.UploadFiles) == PathVerdict.Allowed
            ? new(PathVerdict.Allowed, PublicShareKind.Drop, relative)
            : ShareTarget.Invalid("You may not upload files into this folder, so it can't receive files from a link.");
    }

    private const string DropFolderOnly = "Only a folder can receive files through a link.";

    /// <summary>Items chosen one by one, each checked; the same path given twice counts once.</summary>
    private static ShareTarget Several(IReadOnlyList<string> paths, ShareTargetContext context)
    {
        if (paths.Count == 0)
            return ShareTarget.Invalid("Choose at least one file or folder to share.");
        if (paths.Count > context.MaxItems)
            return TooMany(context.MaxItems);

        var items = new List<string>();
        var seen = new HashSet<string>(LibraryPaths.PathComparer);
        foreach (var path in paths)
        {
            var (verdict, relative, _) = Check(path, context);
            if (verdict != PathVerdict.Allowed)
                return verdict == PathVerdict.Forbidden ? ShareTarget.Forbidden : ShareTarget.NotFound;
            if (seen.Add(relative!))
                items.Add(relative!);
        }
        return new(PathVerdict.Allowed, PublicShareKind.Items, Items: items);
    }

    /// <summary>
    /// The files a search finds now, those that the account may share; refused when it finds more than a share holds.
    /// </summary>
    private static async Task<ShareTarget> SearchedAsync(
        string query,
        string? folder,
        ShareTargetContext context,
        CancellationToken cancellationToken
    )
    {
        var (state, services, maxItems) = context;
        var (paths, search, _) = services;
        if (state.At(paths, folder) is not { IsVisible: true })
            return ShareTarget.NotFound;
        var ask = new SearchAsk
        {
            Query = query,
            Folder = folder,
            Limit = maxItems + 1,
            Visible = state.Visible(),
        };
        if (await search.SearchAsync(ask, cancellationToken) is not { } results)
            return ShareTarget.NotFound;
        if (results.Items.Count > maxItems || results.HasMore)
            return TooMany(maxItems);

        var items = state
            .Seen(paths, results.Items)
            .Select(item => item.Path)
            .Where(path => Check(path, context).Verdict == PathVerdict.Allowed)
            .ToList();
        return items.Count == 0
            ? ShareTarget.Invalid("The search finds no file that you can share.")
            : new(PathVerdict.Allowed, PublicShareKind.Items, Items: items);
    }

    /// <summary>
    /// Whether the account may share <paramref name="path"/>: it exists, isn't the root nor the work folder, and the
    /// account may view and share there. Answers the path normalised and whether it is a folder.
    /// </summary>
    private static (PathVerdict Verdict, string? Relative, bool IsFolder) Check(string path, ShareTargetContext context)
    {
        var (state, _, _) = context;
        var paths = context.Paths;
        if (LibraryPaths.NormalizeRelative(path) is not { Length: > 0 } relative)
            return (PathVerdict.NotFound, null, false);
        if (LibraryPaths.IsWorkFolderRelative(relative) || !paths.TryResolve(relative, out var full))
            return (PathVerdict.NotFound, null, false);
        var isFolder = Directory.Exists(full);
        if (!isFolder && !File.Exists(full))
            return (PathVerdict.NotFound, null, false);

        var view = state.Check(paths, relative, Rights.ViewFiles);
        if (view != PathVerdict.Allowed)
            return (view, null, false);
        return (state.Check(paths, relative, Rights.Share), relative, isFolder);
    }

    private static ShareTarget TooMany(int maxItems) =>
        ShareTarget.Invalid($"A link can give at most {maxItems} files and folders. Choose fewer, or share a folder.");
}
