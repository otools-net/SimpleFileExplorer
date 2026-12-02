using Otools.Net.Sfe.Core.Connections;

namespace Otools.Net.Sfe.Core.Transfers.Jobs;

/// <summary>
/// The connections of a transfer whose sign-in ended (<see cref="RemoteErrorKind.CredentialsEnded"/>), for
/// <see cref="TransferStart.SignInEnded"/> to mark them (a sync run's too).
/// </summary>
internal static class TransferSignIns
{
    /// <summary>
    /// The connections whose sign-in ended: the one side that is a connection; with two, those that refuse a call.
    /// </summary>
    public static Task<List<int>> EndedAsync(TransferStart start, CancellationToken cancellationToken) =>
        EndedAsync((start.FromConnection, start.Source), (start.To.ConnectionId, start.Target), cancellationToken);

    /// <summary>As above, for any two sides (a sync run's): each with its connection, null for the library.</summary>
    public static async Task<List<int>> EndedAsync(
        (int? Id, ITransferEndpoint Side) source,
        (int? Id, ITransferEndpoint Side) target,
        CancellationToken cancellationToken
    )
    {
        var sides = new List<(int Id, ITransferEndpoint Side)>();
        if (source.Id is { } from)
            sides.Add((from, source.Side));
        if (target.Id is { } to)
            sides.Add((to, target.Side));
        if (sides.Count < 2)
            return [.. sides.Select(s => s.Id)];
        var ended = new List<int>();
        foreach (var (id, side) in sides)
        {
            if (await HasEndedAsync(side, cancellationToken))
                ended.Add(id);
        }
        return ended;
    }

    private static async Task<bool> HasEndedAsync(ITransferEndpoint side, CancellationToken cancellationToken)
    {
        try
        {
            await side.GetAsync("", cancellationToken);
            return false;
        }
        catch (RemoteStorageException failure)
        {
            return failure.Kind == RemoteErrorKind.CredentialsEnded;
        }
    }
}
