using Microsoft.Extensions.Logging.Abstractions;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Indexing.IndexTags;
using Otools.Net.Sfe.Core.Connections.ItemChanges;
using Otools.Net.Sfe.Core.Connections.Listings;
using Otools.Net.Sfe.Core.Transfers;
using Otools.Net.Sfe.Core.Transfers.RemoteSide;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// A <see cref="RemoteTransferEndpoint"/> over <paramref name="side"/> as the server makes one, with the tags of
/// <paramref name="services"/>' library and changes told to nobody.
/// </summary>
public static class TestRemoteEndpoints
{
    /// <summary>The endpoint, its calls and listings timed by <paramref name="clock"/>.</summary>
    public static RemoteTransferEndpoint Open(CoreServices services, RemoteTransferSide side, InstantClock clock) =>
        new(
            side,
            new TransferCalls(new ConnectionGates(clock), clock),
            new RemoteListings(clock),
            new ConnectionChanges(NullLogger<ConnectionChanges>.Instance),
            services.Get<RemoteFileTags>()
        );
}
