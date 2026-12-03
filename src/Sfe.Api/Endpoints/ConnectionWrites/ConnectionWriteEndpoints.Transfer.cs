using Otools.Net.Sfe.Api.Endpoints.ConnectionFiles;
using Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.ItemChanges;
using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Api.Endpoints.ConnectionWrites;

/// <summary>A connection's files moved or copied within it, item by item.</summary>
public static partial class ConnectionWriteEndpoints
{
    private static async Task<IResult> TransferAsync(
        int id,
        ConnectionTransferRequest request,
        [AsParameters] ConnectionFileServices files,
        [AsParameters] ConnectionWriteServices writes,
        CancellationToken cancellationToken
    )
    {
        bool? move = request.Kind switch
        {
            "move" => true,
            "copy" => false,
            _ => null,
        };
        if (move is null)
            return Invalid("kind", "Move or copy.");
        if (ConnectionWriteChecks.ConflictOf(request.Conflict) is not { } conflict)
            return Invalid("conflict", "Fail, keepBoth or replace.");
        var right = move.Value ? Rights.MoveFiles : Rights.CopyFiles;
        var (open, answer) = await files.OpenAsync(id, right, write: true, cancellationToken);
        if (open is null)
            return answer!;
        if (!(move.Value ? open.Capabilities.ServerSideMove : open.Capabilities.ServerSideCopy))
            return NotSupported(move.Value);
        if (RemotePaths.Normalize(request.Target) is not { } target)
            return TypedResults.NotFound();
        if (OpenConnection.AnswerOf(open.Check(target, right)) is { } refused)
            return refused;

        return await files.RunAsync(open, async storage =>
        {
            if (target.Length > 0 && await storage.GetAsync(target, cancellationToken) is not { IsFolder: true })
                return TypedResults.NotFound();
            var moves = await ConnectionMoves.CreateAsync(
                open,
                writes,
                files.Current,
                request.KeepAccess,
                cancellationToken
            );
            var step = new ConnectionTransferStep(open, target, conflict, move.Value, writes.Classifier, moves);
            var paths = (request.Paths ?? []).Distinct(StringComparer.Ordinal).Take(MaxItems).ToList();
            if (move.Value && await moves.AskAsync(Movable(step, paths), cancellationToken) is { } ask)
                return ask;
            var results = new List<ConnectionTransferItem>();
            try
            {
                foreach (var asked in paths)
                    results.Add(await TransferOneAsync(step, asked, writes.Changes, cancellationToken));
            }
            finally
            {
                writes.Listings.Forget(id);
            }
            return TypedResults.Ok(new ConnectionTransferResults(results));
        });
    }

    private static async Task<ConnectionTransferItem> TransferOneAsync(
        ConnectionTransferStep step,
        string asked,
        ConnectionChanges changes,
        CancellationToken cancellationToken
    )
    {
        if (RemotePaths.Normalize(asked) is not { Length: > 0 } path)
            return new(asked, FileOperationStatus.NotFound);
        var to = RemotePaths.Combine(step.Target, RemotePaths.NameOf(path));
        if (ItemStatus(step, path, to) is { } stopped)
            return stopped with { Path = asked };

        var (storage, id, capabilities) = (step.Open.Storage, step.Open.Connection.Id, step.Open.Capabilities);
        try
        {
            if (!step.Move)
            {
                var copy = await storage.CopyAsync(path, to, step.Conflict, cancellationToken);
                await changes.ReportAsync(ConnectionItemChange.Copied(id, capabilities, copy), CancellationToken.None);
                return new(asked, FileOperationStatus.Done, Item: ConnectionListings.ToItem(copy, step.Classifier));
            }
            var (place, conflict) = await step.Moves.PlaceAsync(path, to, step.Conflict, cancellationToken);
            var (item, refused) = await step.Moves.MoveAsync(
                path,
                place,
                () => storage.MoveAsync(path, place, conflict, cancellationToken),
                cancellationToken
            );
            if (item is null)
                return new(asked, ConnectionMoves.StatusOf(refused!), refused!.Problem);
            await changes.ReportAsync(ConnectionItemChange.Moved(id, capabilities, path, item), CancellationToken.None);
            return new(asked, FileOperationStatus.Done, Item: ConnectionListings.ToItem(item, step.Classifier));
        }
        catch (RemoteStorageException error) when (StatusOf(error.Kind) is { } status)
        {
            return new(asked, status, error.Message);
        }
    }

    /// <summary>
    /// What stops one item of a move or copy before the provider is called (its place, the target, a move onto
    /// itself or into itself); null when nothing does.
    /// </summary>
    private static ConnectionTransferItem? ItemStatus(ConnectionTransferStep step, string path, string to)
    {
        var comparison = step.Open.Folders.Comparison;
        if (ConnectionWriteChecks.SourceStatus(step.Open, path, step.Move) is { } refused)
            return new(path, refused);
        if (step.Move && to.Equals(path, comparison))
            return new(path, FileOperationStatus.Skipped);
        if (RemotePaths.IsInTree(step.Target, path, comparison))
            return new(path, FileOperationStatus.Invalid, "A folder cannot go into itself.");
        var right = step.Move ? Rights.MoveFiles : Rights.CopyFiles;
        return ConnectionWriteChecks.TargetStatus(step.Open, to, right) is { } held ? new(path, held) : null;
    }

    /// <summary>The items of a move that would be moved (checked as each one is), with where they go.</summary>
    private static IEnumerable<(string From, string To)> Movable(ConnectionTransferStep step, List<string> paths) =>
        paths
            .Select(RemotePaths.Normalize)
            .OfType<string>()
            .Where(path => path.Length > 0)
            .Select(path => (From: path, To: RemotePaths.Combine(step.Target, RemotePaths.NameOf(path))))
            .Where(move => ItemStatus(step, move.From, move.To) is null);
}
