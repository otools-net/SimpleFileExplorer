using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Otools.Net.Sfe.Api.LocalName;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Administration;

/// <summary>
/// A run of the responder over a fake transport (<see cref="MdnsSession"/>): probes, announcements, answers, goodbye,
/// and quiet when another device holds the name.
/// </summary>
[TestClass]
public sealed class MdnsSessionTests
{
    /// <summary>Three probes, then two announcements, on the one card.</summary>
    private const int Starting = 5;

    private static readonly MdnsInterface Card = new(
        7,
        IPAddress.Parse("192.168.1.20"),
        IPAddress.Parse("255.255.255.0")
    );
    private static readonly MdnsHost Host = new("sfe", "http", 5080, [Card]);
    private static readonly IPEndPoint Phone = new(IPAddress.Parse("192.168.1.30"), MdnsResponder.Port);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task TheNameIsProbedAnnouncedAnsweredAndSaidGoodbyeTo()
    {
        using var transport = new FakeMdnsTransport();
        var status = new LocalNameStatus();
        using var stop = new CancellationTokenSource();
        var run = Session(transport, status).RunAsync(stop.Token);

        await transport.WaitForSentAsync(Starting, TestContext.CancellationToken);
        transport.Receive(new MdnsPacket(Question("sfe.local"), Phone, Card.Index));
        transport.Receive(new MdnsPacket(Question("sfe.local"), Phone, Card.Index + 1)); // a card not answered on
        await transport.WaitForSentAsync(Starting + 1, TestContext.CancellationToken);
        await stop.CancelAsync();
        await run;
        var sent = transport.Sent.Select(reply => DnsReader.Read(reply.Packet)!).ToList();

        Assert.IsTrue(sent.Take(3).All(probe => !probe.IsResponse && probe.Authorities.Count == 1), "Three probes");
        Assert.IsTrue(sent.Skip(3).Take(2).All(announcement => announcement.Answers.Count == 6), "Two announcements");
        Assert.AreEqual(DnsTypes.A, sent[5].Answers.Single().Type, "The answer");
        Assert.HasCount(7, sent, "One answer only: the other card's query is left alone");
        Assert.IsTrue(sent[6].Answers.All(record => record.Ttl == 0), "The goodbye");
        Assert.IsTrue(transport.Sent.All(reply => reply.Destination.Equals(MdnsResponder.GroupEndPoint)));
        Assert.AreEqual(LocalNameState.Announced, status.State);
        Assert.AreEqual("http://sfe.local:5080", status.Origin);
    }

    [TestMethod]
    public async Task AnotherDeviceAnsweringForTheNameMakesSfeKeepQuiet()
    {
        using var transport = new FakeMdnsTransport();
        var status = new LocalNameStatus();
        var other = new IPEndPoint(IPAddress.Parse("192.168.1.99"), MdnsResponder.Port);
        var theirs = MdnsRecords.Address(Host, Card with { Address = other.Address });
        transport.Receive(new MdnsPacket(Question("sfe.local"), Phone, Card.Index));
        transport.Receive(new MdnsPacket(DnsWriter.Write(new DnsMessage(0, true, [], [theirs], [], [])), other, 7));

        await Session(transport, status).RunAsync(TestContext.CancellationToken);

        Assert.AreEqual(LocalNameState.Conflict, status.State);
        Assert.IsNull(status.Origin);
        Assert.IsTrue(transport.Sent.All(reply => !DnsReader.Read(reply.Packet)!.IsResponse), "Probes only");
    }

    [TestMethod]
    public async Task SfesOwnAnswersHeardBackAreNoClaim()
    {
        using var transport = new FakeMdnsTransport();
        var status = new LocalNameStatus();
        using var stop = new CancellationTokenSource();
        var ours = new MdnsResponder(Host).Announcement(Card);
        transport.Receive(new MdnsPacket(ours, new IPEndPoint(Card.Address, MdnsResponder.Port), Card.Index));
        var run = Session(transport, status).RunAsync(stop.Token);

        await transport.WaitForSentAsync(Starting, TestContext.CancellationToken);
        await stop.CancelAsync();
        await run;

        Assert.AreEqual(LocalNameState.Announced, status.State);
    }

    private static MdnsSession Session(FakeMdnsTransport transport, LocalNameStatus status) =>
        new(
            new MdnsResponder(Host),
            transport,
            status,
            NullLogger.Instance,
            new MdnsTiming(TimeSpan.Zero, TimeSpan.Zero)
        );

    private static byte[] Question(string name) =>
        DnsWriter.Write(new DnsMessage(0, false, [new DnsQuestion(name, DnsTypes.A)], [], [], []));
}
