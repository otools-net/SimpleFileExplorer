using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Otools.Net.Sfe.Client.Files;
using Otools.Net.Sfe.Client.Http;

namespace Otools.Net.Sfe.Client.Connections;

/// <summary>
/// Moves and copies inside one connection (<c>files/transfer</c>): done by the provider at once, a result per item,
/// in batches of paths.
/// </summary>
internal sealed class InPlaceTransfers
{
    private readonly SfeTransport _transport;
    private readonly SfeConnection _connection;

    public InPlaceTransfers(SfeTransport transport, SfeConnection connection)
    {
        _transport = transport;
        _connection = connection;
    }

    /// <summary>
    /// Moves or copies <paramref name="paths"/> into <paramref name="targetFolder"/>, after checking the provider
    /// does it on its side.
    /// </summary>
    public async Task<IReadOnlyList<SfeConnectionTransferResult>> TransferAsync(
        SfeJobKind kind,
        IEnumerable<string> paths,
        string targetFolder,
        SfeConnectionTransferOptions? options,
        CancellationToken cancellationToken
    )
    {
        var needed =
            kind == SfeJobKind.Move ? SfeConnectionCapability.ServerSideMove : SfeConnectionCapability.ServerSideCopy;
        await _connection.RequireAsync(needed, cancellationToken).ConfigureAwait(false);
        options ??= new SfeConnectionTransferOptions();
        var target = SfePath.Normalize(targetFolder);
        var conflict = ConflictWord(options.Conflicts);
        return await PathBatches
            .CollectAsync(paths, async batch =>
            {
                var body = new InPlaceTransfer(kind, batch, target, conflict, options.KeepAccess);
                var request = SfeRequest.Post(_connection.Place.Route("files/transfer"), body);
                var answer = await _transport
                    .ReadAsync<InPlaceTransferAnswer>(request, cancellationToken)
                    .ConfigureAwait(false);
                return (IEnumerable<SfeConnectionTransferResult>)answer.Items;
            })
            .ConfigureAwait(false);
    }

    /// <summary>
    /// <see cref="TransferAsync"/> as <see cref="ISfeFileStore"/> has it: a job that has ended, each item's result in
    /// <see cref="SfeJobStatus.Results"/> (a clash left by Skip is <see cref="SfeItemStatus.Skipped"/>, as in the
    /// library). Only <see cref="SfeJobOptions.Conflicts"/> and <see cref="SfeJobOptions.KeepAccess"/> are used.
    /// </summary>
    public async Task<SfeJob> StartAsync(
        SfeJobKind kind,
        IEnumerable<string> paths,
        string targetFolder,
        SfeJobOptions? options,
        CancellationToken cancellationToken
    )
    {
        options ??= new SfeJobOptions();
        var started = DateTimeOffset.UtcNow;
        var transfer = new SfeConnectionTransferOptions
        {
            Conflicts = options.Conflicts,
            KeepAccess = options.KeepAccess,
        };
        var results = await TransferAsync(kind, paths, targetFolder, transfer, cancellationToken).ConfigureAwait(false);
        var skipped = options.Conflicts == SfeConflictChoice.Skip;
        var items = results.Select(result => JobItem(result, skipped)).ToList();
        var status = new SfeJobStatus
        {
            Kind = kind,
            State = SfeJobState.Completed,
            Target = SfePath.Normalize(targetFolder),
            Total = items.Count,
            Done = items.Count,
            Results = items,
            Started = started,
            Finished = DateTimeOffset.UtcNow,
            FromConnection = _connection.Id,
            ToConnection = _connection.Id,
        };
        return SfeJob.Ended(_transport, status);
    }

    private static SfeJobItem JobItem(SfeConnectionTransferResult result, bool skipped) =>
        new()
        {
            Path = result.Path,
            NewPath = result.Item?.Path,
            Status = skipped && result.Status == SfeItemStatus.Exists ? SfeItemStatus.Skipped : result.Status,
            Message = result.Message,
        };

    /// <summary>The route's word for a clash: it never waits for an answer, so Ask and Skip leave the item.</summary>
    private static string ConflictWord(SfeConflictChoice choice) =>
        choice switch
        {
            SfeConflictChoice.Replace => "replace",
            SfeConflictChoice.KeepBoth => "keepBoth",
            _ => "fail",
        };
}
