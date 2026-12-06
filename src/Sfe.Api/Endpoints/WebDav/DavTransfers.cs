using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// MOVE and COPY (RFC 4918, §9.8 and §9.9; agents/docs/features/webdav-server.md, §3): the destination checked as
/// any write's address, never onto or into the item itself (403). An item there: <c>Overwrite: F</c> 412; else it
/// goes to the trash first (RFC 4918: deleted, then moved; never merged), but for a save by rename, where the file
/// there keeps its row. A rename in place goes through <see cref="FileRenames"/>, anything else is a move or copy
/// job, waited for.
/// </summary>
internal static partial class DavTransfers
{
    /// <summary>A MOVE or COPY, its item and where it goes.</summary>
    private sealed record Transfer(DavRequest Request, DavPlace Source, DavPlace SourceParent, DavSlot Target)
    {
        public bool IsMove => DavMethods.Is(Request.Method, DavMethods.Move);

        /// <summary>The item stays in its folder.</summary>
        public bool InPlace => LibraryPaths.PathComparer.Equals(SourceParent.Relative, Target.Parent.Relative);
    }

    /// <summary>Answers a MOVE or COPY.</summary>
    public static async Task HandleAsync(DavRequest request)
    {
        if (await TransferOfAsync(request) is not { } transfer)
            return;
        if (!MayTransfer(transfer))
        {
            await DavRights.RefuseAsync(request, transfer.IsMove ? "move this there" : "copy this there");
            return;
        }
        if (OverwriteOf(request.Context) is not { } overwrite)
        {
            await DavAnswers.TextAsync(request.Context, 400, "The Overwrite header must be T or F.");
            return;
        }
        var replaced = transfer.Target.Taken;
        if (replaced)
        {
            if (!overwrite)
            {
                await DavConditions.FailedAsync(request.Context);
                return;
            }
            if (IsSaveByRename(transfer))
            {
                await SaveByRenameAsync(transfer);
                return;
            }
            if (!await RemoveTargetAsync(transfer))
                return;
        }
        if (transfer.IsMove && transfer.InPlace)
            await RenameAsync(transfer, replaced);
        else
            await RunJobAsync(transfer, replaced);
    }

    /// <summary>The item and where it goes, when both may be used; else answered.</summary>
    private static async Task<Transfer?> TransferOfAsync(DavRequest request)
    {
        var context = request.Context;
        var (space, serverFiles) = (request.Space, request.Services.ServerFiles);
        var segments = request.Segments;
        if (DavPlaces.Find(space, segments, serverFiles) is not { } source)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status404NotFound, DavAnswers.Missing);
            return null;
        }
        var (destination, refusal) = DavDestination.Of(context, space.Tenant.Slug);
        if (destination is null)
        {
            await DavAnswers.TextAsync(context, refusal, "The destination must be an address of this space.");
            return null;
        }
        var parent = DavPlaces.Find(space, segments.Take(segments.Count - 1).ToList(), serverFiles)!;
        var target = DavSlot.Find(request, destination, out var writable);
        if (target is null)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status409Conflict, DavAnswers.NoFolder);
            return null;
        }
        if (await RefusedAsync(request, source, target, writable))
            return null;
        return new Transfer(request, source, parent, target);
    }

    /// <summary>Why the item can't go there (answered): onto or into itself, a place nothing is written to.</summary>
    private static async Task<bool> RefusedAsync(DavRequest request, DavPlace source, DavSlot target, bool writable)
    {
        var context = request.Context;
        if (LibraryPaths.PathComparer.Equals(source.Relative, target.Relative))
        {
            await DavAnswers.TextAsync(context, 403, "An item can't be moved or copied onto itself.");
            return true;
        }
        if (source.IsFolder && FolderPolicy.IsSameOrBelow(target.Relative, source.Relative))
        {
            await DavAnswers.TextAsync(context, 403, "A folder can't be moved or copied into itself.");
            return true;
        }
        if (DavMethods.Is(request.Method, DavMethods.Copy) && !CopyDepthIsValid(context, source))
        {
            await DavAnswers.TextAsync(context, 400, "A folder is copied whole (Depth: infinity) or alone (Depth: 0).");
            return true;
        }
        if (!writable || (target.Taken && target.Existing is null))
        {
            await DavRights.RefuseAsync(request, "write there");
            return true;
        }
        return false;
    }

    /// <summary>
    /// The rights of the web app's rename, move or copy of the item (the job checks them again as it runs); checked
    /// before anything at the destination is replaced.
    /// </summary>
    private static bool MayTransfer(Transfer transfer)
    {
        var (request, source, parent, target) = transfer;
        if (!transfer.IsMove)
            return source.Access.Has(Rights.ViewFiles) && target.Parent.Access.Has(Rights.CopyFiles);
        if (transfer.InPlace)
            return DavRights.Throughout(request, source, parent, Rights.RenameFiles);
        return DavRights.Throughout(request, source, parent, Rights.MoveFiles)
            && target.Parent.Access.Has(Rights.MoveFiles);
    }

    /// <summary>
    /// A file moved over a file of its own folder (an editor saving through a temporary file): the file there keeps
    /// its tags.
    /// </summary>
    private static bool IsSaveByRename(Transfer transfer) =>
        transfer is { IsMove: true, InPlace: true, Source.IsFolder: false, Target.Existing.IsFolder: false };

    /// <summary>What is at the destination sent to the trash (with the rights to delete it); else answered.</summary>
    private static async Task<bool> RemoveTargetAsync(Transfer transfer)
    {
        var request = transfer.Request;
        var there = transfer.Target.Existing!;
        if (!DavRights.MayRemove(request, there, transfer.Target.Parent))
        {
            await DavRights.RefuseAsync(request, "replace what is there");
            return false;
        }
        var removed = await DavDelete.RemoveAsync(request, there);
        if (removed.Status == FileOperationStatus.Done)
            return true;
        await AnswerAsync(request, removed.Status, false);
        return false;
    }

    private static async Task RenameAsync(Transfer transfer, bool replaced)
    {
        var request = transfer.Request;
        var renames = request.Get<FileRenames>();
        var result = await DavScans.RetryAsync(
            () =>
                renames.RenameAsync(
                    transfer.Source.Relative,
                    transfer.Target.Name,
                    request.Actor,
                    CancellationToken.None
                ),
            renamed => renamed.Status == FileOperationStatus.ScanRunning,
            request.Aborted
        );
        await AnswerAsync(request, result.Status, replaced);
    }

    /// <summary><c>Overwrite</c>: T (the default) or F; null for anything else.</summary>
    private static bool? OverwriteOf(HttpContext context) =>
        context.Request.Headers["Overwrite"].ToString().Trim().ToUpperInvariant() switch
        {
            "" or "T" => true,
            "F" => false,
            _ => null,
        };

    private static bool CopyDepthIsValid(HttpContext context, DavPlace source)
    {
        var depth = context.Request.Headers["Depth"].ToString().Trim();
        return !source.IsFolder || depth is "" or "0" || depth.Equals("infinity", StringComparison.OrdinalIgnoreCase);
    }
}
