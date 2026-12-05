namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>A resource record of a DNS message.</summary>
/// <param name="Name">The name it is about, dotted, without the final dot.</param>
/// <param name="Type">Its type (<see cref="DnsTypes"/>).</param>
/// <param name="Class">Its class, with the cache-flush bit (<see cref="DnsTypes.TopBit"/>) when set.</param>
/// <param name="Ttl">How long others may keep it, in seconds; 0 says it is gone (RFC 6762 §10.1).</param>
/// <param name="Data">Its data as on the wire; names in it are written whole (never compressed).</param>
public sealed record DnsRecord(string Name, ushort Type, ushort Class, uint Ttl, byte[] Data)
{
    /// <summary>The same record with another time to live and class (for goodbyes and legacy answers).</summary>
    public DnsRecord With(uint ttl, bool cacheFlush) =>
        this with
        {
            Ttl = ttl,
            Class = cacheFlush ? (ushort)(Class | DnsTypes.TopBit) : (ushort)(Class & ~DnsTypes.TopBit),
        };
}
