using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Api.Endpoints.FileManagement;

/// <summary>The space's trash: listed, counted, restored from, emptied; what the caller sees of it.</summary>
public static partial class FileEndpoints
{
    private static readonly string RestoreDescription = $"""
        Back with the tags of its files and a folder's access rules; its folder is made again if it is gone, and
        ` (2)` is added to the name when it is taken there. Answers the restored item; 404, 409
        `{ScanRunningType}`, 500 when the disk refuses.
        """;

    /// <summary>The space's trash: listed, counted, restored from, emptied.</summary>
    private static void MapTrash(RouteGroupBuilder trash)
    {
        trash
            .MapGet("", ListTrashAsync)
            .RequireRight(Rights.DeleteFiles, Rights.DeletePermanently)
            .FolderScoped("lists what the caller deleted, and what was deleted where the caller may delete")
            .WithName("ListTrash")
            .WithSummary("The space's trash, newest first.")
            .WithDescription(
                "Pages of at most 200; `before` is the `next` of the previous page. The first page gives `size`, "
                    + "what the whole trash holds, to those who see all of it (server administrators, and those who "
                    + "manage the space's accounts without folder rules); null otherwise."
            );
        trash
            .MapGet("/count", CountTrashAsync)
            .RequireRight(Rights.DeleteFiles, Rights.DeletePermanently)
            .FolderScoped("counts what the caller deleted, and what was deleted where the caller may delete")
            .WithName("CountTrash")
            .WithSummary("How many files and folders of the trash the caller sees, for the sidebar's Trash link.")
            .WithDescription($"Counted up to {Trash.CountCap}; `more` when there are more.");
        trash
            .MapPost("/{id:int}/restore", RestoreAsync)
            .RequireRight(Rights.DeleteFiles)
            .FolderScoped("files.delete where it was")
            .WithName("RestoreFromTrash")
            .WithSummary("Puts a file or folder of the trash back where it was.")
            .WithDescription(RestoreDescription);
        trash
            .MapDelete("/{id:int}", PurgeAsync)
            .RequireRight(Rights.DeletePermanently)
            .FolderScoped("files.deletePermanently where it was")
            .WithName("DeleteFromTrash")
            .WithSummary("Deletes a file or folder of the trash for good.");
        trash
            .MapDelete("", EmptyAsync)
            .RequireRight(Rights.DeletePermanently)
            .FolderScoped("what the caller sees in the trash and may delete permanently where it was")
            .WithName("EmptyTrash")
            .WithSummary("Deletes for good everything of the trash the caller may.");
    }

    private static async Task<Ok<TrashPage>> ListTrashAsync(
        [AsParameters] TrashServices services,
        CancellationToken cancellationToken,
        int? before = null,
        int? limit = null
    )
    {
        var (trash, paths, _, _, current, _, _) = services;
        var state = await current.GetAsync();
        var page = await trash.ListAsync(before, limit, item => SeesInTrash(state, paths, item), cancellationToken);
        if (before is null && SeesWholeTrash(state))
            page = page with { Size = await trash.SizeAsync(cancellationToken) };
        return TypedResults.Ok(page);
    }

    private static async Task<Ok<TrashCount>> CountTrashAsync(
        TrashListing trash,
        LibraryPaths paths,
        CurrentAccess current,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        return TypedResults.Ok(await trash.CountAsync(item => SeesInTrash(state, paths, item), cancellationToken));
    }

    private static async Task<Results<Ok<LibraryItem>, NotFound, ForbidHttpResult, ProblemHttpResult>> RestoreAsync(
        [AsParameters] TrashServices services,
        TagService tags,
        int id,
        CancellationToken cancellationToken
    )
    {
        var (trash, paths, serverFiles, workFolder, current, restorer, _) = services;
        var state = await current.GetAsync();
        if (await trash.FindAsync(id, cancellationToken) is not { } item || !SeesInTrash(state, paths, item))
            return TypedResults.NotFound();
        if (state.Check(paths, ParentOf(item.Path), Rights.DeleteFiles) != PathVerdict.Allowed)
            return TypedResults.Forbid();
        // Deleted before links leaving the library became read only: it is not put back through one.
        if (paths.TryResolve(item.Path, out var original) && ProtectedFromWrites(original, serverFiles, workFolder))
            return TypedResults.Problem(ReadOnlyThroughLink, statusCode: StatusCodes.Status403Forbidden);
        var result = await restorer.RestoreAsync(id, Actor(state), cancellationToken);
        return result.Status switch
        {
            FileOperationStatus.Done => TypedResults.Ok(
                (await tags.AttachIndexDataAsync([result.Item!], cancellationToken))[0]
            ),
            FileOperationStatus.NotFound => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status404NotFound
            ),
            FileOperationStatus.ScanRunning => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status409Conflict,
                type: ScanRunningType
            ),
            FileOperationStatus.Exists => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status409Conflict,
                type: ExistsType
            ),
            _ => TypedResults.Problem(result.Message, statusCode: StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult>> PurgeAsync(
        [AsParameters] TrashServices services,
        int id,
        CancellationToken cancellationToken
    )
    {
        var (trash, paths, _, _, current, _, purge) = services;
        var state = await current.GetAsync();
        if (await trash.FindAsync(id, cancellationToken) is not { } item || !SeesInTrash(state, paths, item))
            return TypedResults.NotFound();
        if (state.Check(paths, ParentOf(item.Path), Rights.DeletePermanently) != PathVerdict.Allowed)
            return TypedResults.Forbid();
        return await purge.PurgeAsync(id, Actor(state), cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static async Task<Ok<EmptiedTrash>> EmptyAsync(
        [AsParameters] TrashServices services,
        CancellationToken cancellationToken
    )
    {
        var (trash, paths, _, _, current, _, purge) = services;
        var state = await current.GetAsync();
        var purged = 0;
        // What the caller sees and may delete for good where it was, page by page (each page's rows go as it is
        // purged).
        while (true)
        {
            var page = await trash.ListAsync(
                null,
                Trash.MaxPageSize,
                item =>
                    SeesInTrash(state, paths, item)
                    && state.Check(paths, ParentOf(item.Path), Rights.DeletePermanently) == PathVerdict.Allowed,
                cancellationToken
            );
            var before = purged;
            foreach (var item in page.Items)
            {
                if (await purge.PurgeAsync(item.Id, Actor(state), cancellationToken))
                    purged++;
            }
            if (!page.HasMore || purged == before)
                break;
        }
        return TypedResults.Ok(new EmptiedTrash(purged));
    }

    /// <summary>Every entry passes <see cref="SeesInTrash"/>: its total tells nothing of what is hidden.</summary>
    private static bool SeesWholeTrash(AccessState state) =>
        state.Access.IsServerAdmin || (state.Access.FolderPolicy.IsUnrestricted && state.Has(Rights.ManageMembers));

    /// <summary>
    /// The caller sees a trash entry: one they deleted, or one deleted where they may delete (to the trash or for
    /// good); server administrators see them all. A folder that had access rules of its own (kept in the entry until a
    /// restore) may have been hidden from people who may delete in its parent: only those who manage the space's access
    /// see it.
    /// </summary>
    private static bool SeesInTrash(AccessState state, LibraryPaths paths, TrashItem item) =>
        state.Access.IsServerAdmin
        || (state.User is { } user && item.DeletedById == user.Id)
        || (
            item.HasRules
                ? state.Has(Rights.ManageMembers)
                : state.Check(paths, ParentOf(item.Path), Rights.DeleteFiles) == PathVerdict.Allowed
                    || state.Check(paths, ParentOf(item.Path), Rights.DeletePermanently) == PathVerdict.Allowed
        );
}
