using System.Net;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// Answers mDNS questions about one host (RFC 6762) and its DNS-SD service (RFC 6763), with the records of
/// <see cref="MdnsRecords"/>; pure, without sockets (<see cref="MdnsSession"/> carries the packets). Only queries sent
/// from the card's own network are answered (§11).
/// </summary>
public sealed class MdnsResponder(MdnsHost host)
{
    /// <summary>The mDNS port.</summary>
    public const int Port = 5353;

    /// <summary>The longest time to live of a legacy unicast answer (§6.7).</summary>
    public const uint LegacyTtl = 10;

    /// <summary>The IPv4 multicast group of mDNS.</summary>
    public static readonly IPAddress Group = IPAddress.Parse("224.0.0.251");

    /// <summary>The group and port every mDNS device listens to.</summary>
    public static IPEndPoint GroupEndPoint => new(Group, Port);

    /// <summary>The host answered for.</summary>
    public MdnsHost Host => host;

    /// <summary>
    /// The answer to <paramref name="query"/>, received on <paramref name="via"/> from <paramref name="source"/>;
    /// null when it asks nothing of ours, isn't a query, or comes from another network.
    /// </summary>
    public MdnsReply? Answer(DnsMessage query, IPEndPoint source, MdnsInterface via)
    {
        if (query.IsResponse || !via.IsOnSameNetwork(source.Address))
            return null;
        var answers = query
            .Questions.SelectMany(question => AnswersTo(question, via))
            .DistinctBy(Key)
            .Where(record => !query.Answers.Any(known => AlreadyKnown(known, record)))
            .ToList();
        if (answers.Count == 0)
            return null;

        var additionals = Additionals(answers, via);
        // A resolver asking from another port than 5353 is a plain DNS client (§6.7): it gets its question back, its
        // id, short lives, no cache-flush bit, to itself.
        if (source.Port != Port)
        {
            var legacy = new DnsMessage(
                query.Id,
                IsResponse: true,
                query.Questions,
                [.. answers.Select(Legacy)],
                [],
                [.. additionals.Select(Legacy)]
            );
            return new MdnsReply(DnsWriter.Write(legacy), source);
        }

        var destination = query.Questions.Any(question => question.UnicastWanted) ? source : GroupEndPoint;
        return new MdnsReply(DnsWriter.Write(new DnsMessage(0, true, [], answers, [], additionals)), destination);
    }

    /// <summary>
    /// <paramref name="message"/>, sent by another device, answers for the host's name or service instance: someone
    /// else uses the name (§9).
    /// </summary>
    public bool IsClaimedBy(DnsMessage message)
    {
        if (!message.IsResponse)
            return false;
        return message
            .Answers.Concat(message.Additionals)
            .Any(record =>
                record.Ttl > 0
                && record.Type != DnsTypes.Nsec
                && (Same(record.Name, host.HostName) || Same(record.Name, host.InstanceName))
            );
    }

    /// <summary>
    /// A probe (§8.1): may anyone else answer for the name? Asked for every type, answer wanted to this card, the
    /// records proposed in the authority section.
    /// </summary>
    public byte[] Probe(MdnsInterface via) =>
        DnsWriter.Write(
            new DnsMessage(
                0,
                IsResponse: false,
                [new DnsQuestion(host.HostName, DnsTypes.Any, UnicastWanted: true)],
                [],
                [MdnsRecords.Address(host, via).With(MdnsRecords.HostTtl, cacheFlush: false)],
                []
            )
        );

    /// <summary>Every record, unasked (§8.3); with <paramref name="goodbye"/>, a time to live of 0 (§10.1).</summary>
    public byte[] Announcement(MdnsInterface via, bool goodbye = false)
    {
        var records = MdnsRecords.All(host, via);
        if (goodbye)
            records = [.. records.Select(record => record with { Ttl = 0 })];
        return DnsWriter.Write(new DnsMessage(0, true, [], records, [], []));
    }

    private IEnumerable<DnsRecord> AnswersTo(DnsQuestion question, MdnsInterface via)
    {
        bool Asks(ushort type) => question.Type == type || question.Type == DnsTypes.Any;

        if (Same(question.Name, host.HostName))
        {
            if (Asks(DnsTypes.A))
                yield return MdnsRecords.Address(host, via);
            if (question.Type is DnsTypes.Aaaa or DnsTypes.Any)
                yield return MdnsRecords.NoOtherAddress(host);
        }
        else if (Same(question.Name, host.InstanceName))
        {
            if (Asks(DnsTypes.Srv))
                yield return MdnsRecords.ServiceLocation(host);
            if (Asks(DnsTypes.Txt))
                yield return MdnsRecords.ServiceText(host);
        }
        else if (Asks(DnsTypes.Ptr))
        {
            if (Same(question.Name, host.ServiceType))
                yield return MdnsRecords.ServicePointer(host);
            if (Same(question.Name, MdnsRecords.ServicesName))
                yield return MdnsRecords.ServiceTypeListed(host);
        }
    }

    /// <summary>
    /// What the asker will want next (RFC 6763 §12): after the service pointer the instance's records, after those the
    /// host's address, after the address that there is no other; less what the answers already hold.
    /// </summary>
    private List<DnsRecord> Additionals(List<DnsRecord> answers, MdnsInterface via)
    {
        var types = answers.Select(record => record.Type).ToHashSet();
        var wanted = new List<DnsRecord>();
        if (types.Contains(DnsTypes.Ptr) && answers.Any(record => Same(record.Name, host.ServiceType)))
            wanted.AddRange([MdnsRecords.ServiceLocation(host), MdnsRecords.ServiceText(host)]);
        if (types.Contains(DnsTypes.Srv) || wanted.Count > 0)
            wanted.Add(MdnsRecords.Address(host, via));
        if (types.Contains(DnsTypes.A) || wanted.Count > 0)
            wanted.Add(MdnsRecords.NoOtherAddress(host));
        var given = answers.Select(Key).ToHashSet();
        return [.. wanted.Where(record => !given.Contains(Key(record)))];
    }

    /// <summary>
    /// The asker already holds <paramref name="ours"/> with at least half its life left (known-answer suppression,
    /// §7.1).
    /// </summary>
    private static bool AlreadyKnown(DnsRecord known, DnsRecord ours) =>
        Key(known) == Key(ours) && known.Data.AsSpan().SequenceEqual(ours.Data) && known.Ttl >= ours.Ttl / 2;

    private static DnsRecord Legacy(DnsRecord record) =>
        record.With(Math.Min(record.Ttl, LegacyTtl), cacheFlush: false);

    private static (string, ushort) Key(DnsRecord record) => (record.Name.ToLowerInvariant(), record.Type);

    private static bool Same(string name, string other) =>
        string.Equals(name, other, StringComparison.OrdinalIgnoreCase);
}
