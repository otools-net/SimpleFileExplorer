using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Api.Security.JobChecks;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Files.StreamedWrites;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>MOVE and COPY elsewhere: a job of the space, waited for; and the save by rename.</summary>
internal static partial class DavTransfers
{
    /// <summary>
    /// A move or copy job under the destination's name, waited for (the client gone, it goes on and shows in the
    /// account's operations panel). A folder copied alone (<c>Depth: 0</c>) is a new folder.
    /// </summary>
    private static async Task RunJobAsync(Transfer transfer, bool replaced)
    {
        var request = transfer.Request;
        if (!transfer.IsMove && transfer.Source.IsFolder && request.Context.Request.Headers["Depth"] == "0")
        {
            await CopyFolderAloneAsync(transfer, replaced);
            return;
        }
        if (transfer.IsMove && transfer.Source.IsFolder)
            await LogGainsAsync(transfer);
        var job = new FileJobRequest(
            transfer.IsMove ? FileJobKind.Move : FileJobKind.Copy,
            [transfer.Source.Relative],
            transfer.Target.Parent.Relative,
            // What was there is gone already: a name taken meanwhile is left as it is (412).
            ConflictChoice.Skip,
            KeepTags: true,
            NewName: transfer.Target.Name
        );
        FileJobView view;
        try
        {
            view = await request.Get<FileJobs>().RunAsync(job, request.Actor, AccessOf(request), request.Aborted);
        }
        catch (OperationCanceledException) when (request.Aborted.IsCancellationRequested)
        {
            return;
        }
        var status = view.Results.FirstOrDefault()?.Status ?? FileOperationStatus.Failed;
        await AnswerAsync(request, status, replaced);
    }

    private static async Task CopyFolderAloneAsync(Transfer transfer, bool replaced)
    {
        var (request, _, _, target) = transfer;
        var operations = request.Get<FileOperations>();
        var result = await DavScans.RetryAsync(
            () =>
                operations.CreateFolderAsync(
                    target.Parent.Relative,
                    target.Name,
                    request.Actor,
                    CancellationToken.None
                ),
            made => made.Status == FileOperationStatus.ScanRunning,
            request.Aborted
        );
        await AnswerAsync(request, result.Status, replaced);
    }

    private static async Task SaveByRenameAsync(Transfer transfer)
    {
        var (request, source, _, target) = transfer;
        if (!DavRights.MayRemove(request, target.Existing!, target.Parent))
        {
            await DavRights.RefuseAsync(request, "replace what is there");
            return;
        }
        var saves = request.Get<RenameSaves>();
        var keep = DavRights.DeleteRight(request) != Core.Access.RightSets.Rights.DeletePermanently;
        var (status, _) = await DavScans.RetryAsync(
            () => saves.SaveAsync(source.Relative, target.Relative, keep, request.Actor),
            saved => saved.Status == StreamedStatus.ScanRunning,
            request.Aborted
        );
        var answered = status switch
        {
            StreamedStatus.Replaced => FileOperationStatus.Done,
            StreamedStatus.NotFound => FileOperationStatus.NotFound,
            StreamedStatus.ScanRunning => FileOperationStatus.ScanRunning,
            StreamedStatus.Unwritable => FileOperationStatus.Forbidden,
            _ => FileOperationStatus.Failed,
        };
        await AnswerAsync(request, answered, replaced: true);
    }

    /// <summary>
    /// A folder moved where others would see or change more of it: allowed (WebDAV can't ask, the owner chose so),
    /// and logged as a security line naming who gains.
    /// </summary>
    private static async Task LogGainsAsync(Transfer transfer)
    {
        var request = transfer.Request;
        var rules = request.Get<FolderRuleService>();
        var move = new FolderMove(transfer.Source.Relative, transfer.Target.Relative);
        var compared = await rules.CompareMoveAsync(request.Space.Tenant.Id, move, request.Aborted);
        var gains = compared.Value?.Where(change => change.Gains).ToList() ?? [];
        if (gains.Count == 0)
            return;
        request.Services.Logger.LogSecurityWarning(
            "{User} moved the folder {Path} to {Target} through WebDAV, which gives more access to {Count} groups or "
                + "accounts ({Who})",
            BearerTokens.Describe(request.Context, request.Space.State.User?.UserName),
            transfer.Source.Relative,
            transfer.Target.Relative,
            gains.Count,
            string.Join(
                ", ",
                gains.Select(g => g.Principal.GroupId is { } group ? $"group {group}" : $"account {g.Principal.UserId}")
            )
        );
    }

    /// <summary>What the caller may do, read again at each item of the job (the token's limits kept).</summary>
    private static FileJobAccess AccessOf(DavRequest request)
    {
        var space = request.Space;
        return new FileJobAccess(
            request.Get<AccessService>(),
            // The server's: a space's container doesn't hold it.
            request.Context.RequestServices.GetRequiredService<RightsEvaluator>(),
            space.Paths,
            request.Services.ServerFiles,
            space.Work,
            space.Tenant,
            space.State.User?.Id,
            request.Services.Current.JobToken()
        );
    }

    /// <summary>The answer to a MOVE or COPY: 201 (made), 204 (over an item there), or why not.</summary>
    private static Task AnswerAsync(DavRequest request, FileOperationStatus status, bool replaced)
    {
        var context = request.Context;
        switch (status)
        {
            case FileOperationStatus.Done:
                context.Response.StatusCode = replaced ? StatusCodes.Status204NoContent : StatusCodes.Status201Created;
                return Task.CompletedTask;
            case FileOperationStatus.Exists or FileOperationStatus.Skipped:
                return DavConditions.FailedAsync(context);
            case FileOperationStatus.NotFound:
                return DavAnswers.TextAsync(context, StatusCodes.Status404NotFound, DavAnswers.Missing);
            case FileOperationStatus.Forbidden:
                return DavRights.RefuseAsync(request, "do this there");
            case FileOperationStatus.Invalid:
                return DavAnswers.TextAsync(context, StatusCodes.Status403Forbidden, DavAnswers.BadName);
            case FileOperationStatus.ScanRunning:
                return DavScans.BusyAsync(context);
            case FileOperationStatus.Conflict:
                return DavAnswers.TextAsync(
                    context,
                    StatusCodes.Status409Conflict,
                    "Folder rules are set for a folder of this name: an administrator can remove them first."
                );
            default:
                return DavAnswers.TextAsync(context, StatusCodes.Status500InternalServerError, DavAnswers.DiskRefused);
        }
    }
}
