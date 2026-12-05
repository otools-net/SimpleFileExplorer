using System.Net;
using Otools.Net.Sfe.Api.LocalName;

namespace Otools.Net.Sfe.Tests.Administration;

/// <summary>
/// The mDNS responder (<see cref="MdnsResponder"/>, <see cref="DnsReader"/>, <see cref="DnsWriter"/>): queries in,
/// answers out, the bytes checked against the layouts of RFC 1035 §4.1 and RFC 6762 §18. No socket.
/// </summary>
[TestClass]
public sealed class MdnsResponderTests
{
    /// <summary><c>sfe.local</c> as labels: 3 "sfe", 5 "local", the root.</summary>
    private const string SfeLocal = "03736665056C6F63616C00";

    private static readonly MdnsInterface Card = new(
        7,
        IPAddress.Parse("192.168.1.20"),
        IPAddress.Parse("255.255.255.0")
    );
    private static readonly MdnsHost Host = new("sfe", "http", 5080, [Card]);
    private static readonly IPEndPoint Phone = new(IPAddress.Parse("192.168.1.30"), MdnsResponder.Port);

    [TestMethod]
    public void AnAddressQueryGetsTheCardsAddressMulticastWithItsNsec()
    {
        var query = Query(Header(id: 0, questions: 1) + SfeLocal + "0001" + "0001");

        var reply = new MdnsResponder(Host).Answer(query, Phone, Card)!;

        Assert.AreEqual(MdnsResponder.GroupEndPoint, reply.Destination);
        var expected =
            "0000" // id 0 (RFC 6762 §18.1)
            + "8400" // QR, AA (§18.2, §18.4)
            + "0000"
            + "0001"
            + "0000"
            + "0001" // no question, one answer, one additional
            + SfeLocal
            + "0001"
            + "8001"
            + "00000078"
            + "0004"
            + "C0A80114" // A, IN + cache flush, 120 s
            + SfeLocal
            + "002F"
            + "8001"
            + "00000078"
            + "000E"
            + SfeLocal
            + "000140"; // NSEC: only A (§6.1)
        Assert.AreEqual(expected, Convert.ToHexString(reply.Packet));
    }

    [TestMethod]
    public void ACompressedNameIsReadAndCaseDoesNotMatter()
    {
        // Two questions; the second points back to "local" in the first (offset 12 + 4 = 0x10).
        var packet =
            Header(id: 0, questions: 2)
            + "036E6173"
            + "056C6F63616C00"
            + "0001"
            + "0001"
            + "03534645"
            + "C010"
            + "0001"
            + "0001";

        var message = DnsReader.Read(Convert.FromHexString(packet))!;
        var reply = new MdnsResponder(Host).Answer(message, Phone, Card)!;

        Assert.AreEqual("SFE.local", message.Questions[1].Name);
        Assert.AreEqual(1, Read(reply).Answers.Count(record => record.Type == DnsTypes.A));
    }

    [TestMethod]
    public void AResolverAskingFromAnotherPortGetsALegacyUnicastAnswer()
    {
        var query = Query(Header(id: 0x1234, questions: 1) + SfeLocal + "0001" + "0001");
        var resolver = new IPEndPoint(IPAddress.Parse("192.168.1.30"), 49152);

        var reply = new MdnsResponder(Host).Answer(query, resolver, Card)!;
        var answer = Read(reply);

        Assert.AreEqual(resolver, reply.Destination, "Sent to the resolver alone (RFC 6762 §6.7)");
        Assert.AreEqual(0x1234, answer.Id, "Its id echoed");
        Assert.AreEqual("sfe.local", answer.Questions.Single().Name, "Its question repeated");
        var address = answer.Answers.Single();
        Assert.AreEqual(MdnsResponder.LegacyTtl, address.Ttl, "Ten seconds at most");
        Assert.AreEqual(DnsTypes.InternetClass, address.Class, "No cache-flush bit");
        Assert.AreEqual("8400", Convert.ToHexString(reply.Packet, 2, 2));
    }

    [TestMethod]
    public void TheQuBitGetsAnAnswerSentToTheAskerAlone()
    {
        var query = Query(Header(id: 0, questions: 1) + SfeLocal + "0001" + "8001");

        var reply = new MdnsResponder(Host).Answer(query, Phone, Card)!;

        Assert.AreEqual(Phone, reply.Destination);
    }

    [TestMethod]
    public void AnIpv6QuestionGetsTheNsecSayingThereIsNone()
    {
        var query = Query(Header(id: 0, questions: 1) + SfeLocal + "001C" + "0001");

        var answer = Read(new MdnsResponder(Host).Answer(query, Phone, Card)!);

        Assert.AreEqual(DnsTypes.Nsec, answer.Answers.Single().Type);
        Assert.IsEmpty(answer.Additionals);
    }

    [TestMethod]
    public void BrowsingHttpServicesFindsSfeWithItsPortAndAddress()
    {
        var browse = Query(Header(id: 0, questions: 1) + "055F68747470045F746370056C6F63616C00" + "000C" + "0001");

        var answer = Read(new MdnsResponder(Host).Answer(browse, Phone, Card)!);

        var pointer = answer.Answers.Single();
        Assert.AreEqual("_http._tcp.local", pointer.Name);
        Assert.AreEqual(Convert.ToHexString(DnsWriter.Name("SFE (sfe)._http._tcp.local")), Hex(pointer.Data));
        var location = answer.Additionals.Single(record => record.Type == DnsTypes.Srv);
        Assert.AreEqual("0000" + "0000" + "13D8" + SfeLocal, Hex(location.Data), "Priority, weight, port 5080, host");
        Assert.AreEqual("00", Hex(answer.Additionals.Single(record => record.Type == DnsTypes.Txt).Data));
        Assert.AreEqual("C0A80114", Hex(answer.Additionals.Single(record => record.Type == DnsTypes.A).Data));
    }

    [TestMethod]
    public void TheListOfServiceTypesHoldsHttp()
    {
        var services = Query(Header(id: 0, questions: 1) + Name(MdnsRecords.ServicesName) + "000C" + "0001");

        var answer = Read(new MdnsResponder(Host).Answer(services, Phone, Card)!);

        Assert.AreEqual(Convert.ToHexString(DnsWriter.Name("_http._tcp.local")), Hex(answer.Answers.Single().Data));
    }

    [TestMethod]
    public void NothingIsSaidToOtherNamesOtherNetworksOrResponses()
    {
        var responder = new MdnsResponder(Host);
        var otherName = Query(Header(id: 0, questions: 1) + Name("nas.local") + "0001" + "0001");
        var ours = Query(Header(id: 0, questions: 1) + SfeLocal + "0001" + "0001");
        var response = ours with { IsResponse = true };

        Assert.IsNull(responder.Answer(otherName, Phone, Card));
        Assert.IsNull(responder.Answer(ours, new IPEndPoint(IPAddress.Parse("192.168.2.30"), 5353), Card));
        Assert.IsNull(responder.Answer(ours, new IPEndPoint(IPAddress.Parse("8.8.8.8"), 5353), Card));
        Assert.IsNull(responder.Answer(response, Phone, Card));
    }

    [TestMethod]
    public void AnAnswerTheAskerAlreadyHoldsIsNotRepeated()
    {
        var known = MdnsRecords.Address(Host, Card);
        var query = Query(Header(id: 0, questions: 1) + SfeLocal + "0001" + "0001") with { Answers = [known] };
        var stale = query with { Answers = [known with { Ttl = 10 }] };

        Assert.IsNull(new MdnsResponder(Host).Answer(query, Phone, Card), "Known with its whole life (RFC 6762 §7.1)");
        Assert.IsNotNull(new MdnsResponder(Host).Answer(stale, Phone, Card), "Under half its life: answered");
    }

    [TestMethod]
    [DataRow("0000", DisplayName = "cut inside the header")]
    [DataRow("000000000001000000000000" + "0373666505", DisplayName = "cut inside a name")]
    [DataRow("000000000001000000000000" + "C00C" + "00010001", DisplayName = "a pointer to itself")]
    [DataRow("000000000001000000000000" + "4061" + "00010001", DisplayName = "a label of 64 bytes")]
    [DataRow("000084000000000100000000" + SfeLocal + "000180010000007800FF", DisplayName = "data past the end")]
    public void AMalformedPacketIsRefused(string hex) => Assert.IsNull(DnsReader.Read(Convert.FromHexString(hex)));

    [TestMethod]
    public void AnotherDevicesAnswerForTheNameIsAClaim()
    {
        var responder = new MdnsResponder(Host);
        var theirs = MdnsRecords.Address(Host, Card with { Address = IPAddress.Parse("192.168.1.99") });
        var claim = new DnsMessage(0, true, [], [theirs], [], []);
        var goodbye = claim with { Answers = [theirs with { Ttl = 0 }] };
        var question = claim with { IsResponse = false };

        Assert.IsTrue(responder.IsClaimedBy(DnsReader.Read(DnsWriter.Write(claim))!));
        Assert.IsFalse(responder.IsClaimedBy(goodbye), "A goodbye frees the name");
        Assert.IsFalse(responder.IsClaimedBy(question));
    }

    [TestMethod]
    public void AProbeAsksForEveryTypeWithTheProposedAddress()
    {
        var probe = DnsReader.Read(new MdnsResponder(Host).Probe(Card))!;

        Assert.IsFalse(probe.IsResponse);
        Assert.AreEqual(new DnsQuestion("sfe.local", DnsTypes.Any, UnicastWanted: true), probe.Questions.Single());
        Assert.AreEqual("C0A80114", Hex(probe.Authorities.Single().Data));
    }

    [TestMethod]
    public void AGoodbyeAnnouncesEveryRecordWithATimeToLiveOfZero()
    {
        var hello = DnsReader.Read(new MdnsResponder(Host).Announcement(Card))!;
        var goodbye = DnsReader.Read(new MdnsResponder(Host).Announcement(Card, goodbye: true))!;

        Assert.HasCount(6, hello.Answers);
        Assert.IsTrue(hello.Answers.All(record => record.Ttl > 0));
        Assert.IsTrue(goodbye.Answers.All(record => record.Ttl == 0));
    }

    private static string Header(ushort id, int questions) => $"{id:X4}0000{questions:X4}000000000000";

    private static string Name(string name) => Convert.ToHexString(DnsWriter.Name(name));

    private static DnsMessage Query(string hex) => DnsReader.Read(Convert.FromHexString(hex))!;

    private static DnsMessage Read(MdnsReply reply) => DnsReader.Read(reply.Packet)!;

    private static string Hex(byte[] bytes) => Convert.ToHexString(bytes);
}
