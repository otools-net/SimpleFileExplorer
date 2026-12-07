using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// Files that guests send through a drop link (agents/docs/features/file-drop.md): the space's resumable uploads
/// (<see cref="Uploads"/>) started, fed and finished as the link's owner now, into the link's folder only, one file
/// name at a time (no folders), a name taken kept as both (never replaced, never told). The link's total counts the
/// files being sent at their full size, under one lock per link, so uploads at once can't pass it; a finished file
/// counts on the row, and the owner is told (<see cref="DropArrivals"/>). Unfinished uploads stay in the work folder,
/// invisible, until finished, cancelled or swept as every upload is.
/// </summary>
public sealed partial class SharedDrops(PublicShareGuests guests, ShareGates gates, ILogger<SharedDrops> logger)
{
    /// <summary>Unfinished uploads one drop link may have at once.</summary>
    public const int MaxUnfinished = 20;

    /// <summary>Files one drop link may receive in all.</summary>
    public const int MaxFiles = 10_000;

    /// <summary>Chunks of one drop link written at once, whoever sends them.</summary>
    public const int ChunksAtOnce = 8;

    private const long Megabyte = 1024L * 1024;

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The largest file the drop link takes: its own limit and the space's for every upload, the smaller; null when
    /// neither is set (its total still holds).
    /// </summary>
    internal static long? MaxFileBytes(SharedScope scope)
    {
        var options = scope.Library.GetRequiredService<IOptionsMonitor<SfeOptions>>();
        var space = options.CurrentValue.Files.Uploads.MaxFileSizeMegabytes;
        long? spaceBytes = space > 0 ? space * Megabyte : null;
        return (scope.Share.DropFileLimit, spaceBytes) switch
        {
            ({ } own, { } server) => Math.Min(own, server),
            (var own, var server) => own ?? server,
        };
    }

    /// <summary>Starts a guest's file: its name and size checked, the link's room reserved.</summary>
    internal async Task<DropAnswer> StartAsync(SharedScope scope, SharedDropStart input, CancellationToken token)
    {
        if (NameError(input.Name) is { } nameError)
            return DropAnswer.Invalid(nameError);
        if (input.Size < 0)
            return DropAnswer.Invalid("The size is not valid.");
        if (MaxFileBytes(scope) is { } max && input.Size > max)
            return DropAnswer.TooLarge(input.Name!, max);

        using var held = await gates.EnterAsync(LockOf(scope), 1, Wait, token);
        if (held is null)
            return DropAnswer.Busy;
        var uploads = scope.Library.GetRequiredService<Uploads>();
        if (await RoomRefusalAsync(scope, uploads, input.Size, token) is { } refused)
            return refused;

        var start = new UploadStart(scope.Share.Path, input.Name, input.Size, input.Modified);
        var result = await uploads.StartAsync(start, Actor(scope), new DropAccess(scope), token, scope.Share.Id);
        return result.Status switch
        {
            FileOperationStatus.Done => DropAnswer.Done(result.Upload),
            FileOperationStatus.Invalid => DropAnswer.Invalid(result.Message!),
            FileOperationStatus.Conflict => DropAnswer.Busy,
            FileOperationStatus.Failed => DropAnswer.NoRoom(GuestMessage(result)),
            _ => DropAnswer.Gone,
        };
    }

    /// <summary>
    /// Why there is no room, as a guest may read it: a home folder's limit is the owner's business (the folder's name
    /// and its room stay unsaid, as the link's own total does).
    /// </summary>
    private static string GuestMessage(UploadChunkResult result) =>
        result.OverQuota ? "There is no room left in this folder for more files." : result.Message!;

    /// <summary>A chunk of a guest's file, at the offset the server has.</summary>
    internal async Task<DropAnswer> AppendAsync(SharedScope scope, DropChunk chunk, CancellationToken token)
    {
        if (Own(scope, chunk.UploadId) is null)
            return DropAnswer.Gone;
        using var place = await gates.EnterAsync($"drop-chunks:{scope.Share.Id}", ChunksAtOnce, Wait, token);
        if (place is null)
            return DropAnswer.Busy;

        var chunks = scope.Library.GetRequiredService<UploadChunks>();
        var result = await chunks.AppendAsync(chunk.UploadId, chunk.Offset, chunk.Body, token, chunk.Sha256);
        return result.Status switch
        {
            FileOperationStatus.Done => DropAnswer.Done(result.Upload),
            FileOperationStatus.Conflict => DropAnswer.Elsewhere(result.Upload!),
            FileOperationStatus.NotFound => DropAnswer.Gone,
            _ when result.Damaged => DropAnswer.Damaged,
            FileOperationStatus.Failed => DropAnswer.NoRoom(GuestMessage(result)),
            _ => DropAnswer.Invalid(result.Message!),
        };
    }

    /// <summary>
    /// Puts a guest's file, fully sent, into the link's folder (a name taken: kept as both), counts it and tells the
    /// owner.
    /// </summary>
    internal async Task<DropAnswer> FinishAsync(SharedScope scope, string uploadId, CancellationToken token)
    {
        if (Own(scope, uploadId) is not { } upload)
            return DropAnswer.Gone;
        // Under the link's lock: a start never sees the file neither reserved nor counted.
        using var held = await gates.EnterAsync(LockOf(scope), 1, Wait, token);
        if (held is null)
            return DropAnswer.Busy;

        var finisher = scope.Library.GetRequiredService<UploadFinisher>();
        var actor = Actor(scope);
        var result = await finisher.FinishAsync(uploadId, ConflictChoice.KeepBoth, actor, new DropAccess(scope), token);
        switch (result.Status)
        {
            case FileOperationStatus.Done:
                // The file is in place: counted even if the guest stopped waiting.
                await guests.CountDropAsync(scope.Share.Id, upload.Size, CancellationToken.None);
                scope.Library.GetRequiredService<DropArrivals>().Tell(scope.Share.UserId);
                return DropAnswer.Done(null);
            case FileOperationStatus.Invalid:
                return DropAnswer.Invalid(result.Message!);
            case FileOperationStatus.ScanRunning:
                return DropAnswer.Busy;
            case FileOperationStatus.NotFound or FileOperationStatus.Forbidden:
                return DropAnswer.Gone;
            default:
                logger.LogWarning("Public shares: a file sent through share #{Id} was not saved", scope.Share.Id);
                return DropAnswer.NoRoom(result.Message ?? "The file could not be saved.");
        }
    }

    /// <summary>Removes a guest's unfinished file; false when the link has no such upload.</summary>
    internal bool Cancel(SharedScope scope, string uploadId)
    {
        if (Own(scope, uploadId) is null)
            return false;
        return scope.Library.GetRequiredService<Uploads>().Cancel(uploadId, Actor(scope));
    }

    /// <summary>
    /// Why the link can't take a file of <paramref name="size"/> now: too many being sent, or its total or number of
    /// files reached, counting the files being sent at their full size.
    /// </summary>
    private async Task<DropAnswer?> RoomRefusalAsync(
        SharedScope scope,
        Uploads uploads,
        long size,
        CancellationToken token
    )
    {
        var pending = uploads.OfShare(scope.Share.Id);
        if (pending.Count >= MaxUnfinished)
            return DropAnswer.Busy;
        // Read from the database, not the cached copy of the link: the counts of every upload finished so far.
        var (bytes, files) = await guests.DroppedAsync(scope.Share.Id, token);
        var reserved = pending.Sum(u => u.Size);
        var full = files + pending.Count >= MaxFiles || bytes + reserved + size > (scope.Share.DropLimit ?? 0);
        return full ? DropAnswer.Full : null;
    }

    /// <summary>The upload <paramref name="uploadId"/> when it is this link's.</summary>
    private static UploadInfo? Own(SharedScope scope, string uploadId) =>
        scope.Library.GetRequiredService<Uploads>().Find(uploadId) is { } upload && upload.ShareId == scope.Share.Id
            ? upload
            : null;

    /// <summary>
    /// Why a guest's name can't be one here, beyond the checks of every upload: a path (a drop takes files, not
    /// folders), a name some system would read as another (Windows' rules, on every system), or a short name of the
    /// 8.3 form (it may name a file that is there under another name).
    /// </summary>
    private static string? NameError(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "A name is needed.";
        if (name.Contains('/') || name.Contains('\\'))
            return "Send files one by one: a name can't hold a folder.";
        if (FileNames.Check(name, portable: true) is { } message)
            return message;
        return ShortName().IsMatch(name)
            ? $"“{name}” can't be sent through this link. Rename the file, then send it again."
            : null;
    }

    private static string LockOf(SharedScope scope) => $"drop:{scope.Share.Id}";

    private static FileActor Actor(SharedScope scope) => new(null, $"A guest of share #{scope.Share.Id}");

    [GeneratedRegex("~[0-9]")]
    private static partial Regex ShortName();
}
