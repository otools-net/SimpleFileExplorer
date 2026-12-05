namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// A DNS message as mDNS uses it (RFC 6762 §18): read by <see cref="DnsReader"/>, written by <see cref="DnsWriter"/>.
/// </summary>
/// <param name="Id">The query's id: 0 in multicast messages, echoed in a legacy unicast answer (§6.7).</param>
/// <param name="IsResponse">The QR bit: a response, not a query.</param>
/// <param name="Questions">The questions.</param>
/// <param name="Answers">The answer records.</param>
/// <param name="Authorities">The authority records: a probe's proposed records (§8.2).</param>
/// <param name="Additionals">The additional records.</param>
public sealed record DnsMessage(
    ushort Id,
    bool IsResponse,
    IReadOnlyList<DnsQuestion> Questions,
    IReadOnlyList<DnsRecord> Answers,
    IReadOnlyList<DnsRecord> Authorities,
    IReadOnlyList<DnsRecord> Additionals
);
