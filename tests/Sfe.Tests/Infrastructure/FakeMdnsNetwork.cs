using System.Net;
using Otools.Net.Sfe.Api.LocalName;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// The test servers' network for the name announcer: one card on 192.168.1.0/24 and a <see cref="FakeMdnsTransport"/>,
/// so that no test sends multicast.
/// </summary>
internal sealed class FakeMdnsNetwork : MdnsNetwork
{
    /// <summary>The one card.</summary>
    public static readonly MdnsInterface Card = new(
        7,
        IPAddress.Parse("192.168.1.20"),
        IPAddress.Parse("255.255.255.0")
    );

    /// <summary>The transport opened last; null before.</summary>
    public FakeMdnsTransport? Transport { get; private set; }

    public override IReadOnlyList<MdnsInterface> Cards() => [Card];

    public override IMdnsTransport Open(IReadOnlyList<MdnsInterface> cards) => Transport = new FakeMdnsTransport();
}
