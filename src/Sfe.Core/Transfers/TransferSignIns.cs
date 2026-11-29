using Otools.Net.Sfe.Core.Connections;

namespace Otools.Net.Sfe.Core.Transfers;

/// <summary>
/// The connections of a transfer whose sign-in ended (<see cref="RemoteErrorKind.CredentialsEnded"/>), for
/// <see cref="TransferStart.SignInEnded"/> to mark them.
/// </summary>
internal static class TransferSignIns
{
    /// <summary>
    /// The connections whose sign-in ended: the one side that is a connection; with two, those that refuse a call.
    /// </summary>
    public static async Task<List<int>> EndedAsync(TransferStart start, CancellationToken token)
    {
        var sides = new List<(int Id, ITransferEndpoint Side)>();
        if (start.FromConnection is { } from)
            sides.Add((from, start.Source));
        if (start.To.ConnectionId is { } to)
            sides.Add((to, start.Target));
        if (sides.Count < 2)
            return [.. sides.Select(s => s.Id)];
        var ended = new List<int>();
        foreach (var (id, side) in sides)
        {
            if (await HasEndedAsync(side, token))
                ended.Add(id);
        }
        return ended;
    }

    private static async Task<bool> HasEndedAsync(ITransferEndpoint side, CancellationToken token)
    {
        try
        {
            await side.GetAsync("", token);
            return false;
        }
        catch (RemoteStorageException failure)
        {
            return failure.Kind == RemoteErrorKind.CredentialsEnded;
        }
    }
}
