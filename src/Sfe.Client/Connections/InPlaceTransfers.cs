using System.Collections.Generic;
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

    /// <summary>The route's word for a clash: it never waits for an answer, so Ask and Skip leave the item.</summary>
    private static string ConflictWord(SfeConflictChoice choice) =>
        choice switch
        {
            SfeConflictChoice.Replace => "replace",
            SfeConflictChoice.KeepBoth => "keepBoth",
            _ => "fail",
        };
}
