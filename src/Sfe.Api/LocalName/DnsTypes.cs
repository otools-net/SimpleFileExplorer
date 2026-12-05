namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>The DNS record types and classes the responder reads and writes (RFC 1035, 2782, 3596, 4034).</summary>
public static class DnsTypes
{
    /// <summary>An IPv4 address.</summary>
    public const ushort A = 1;

    /// <summary>A pointer to another name (DNS-SD: a service type to its instances).</summary>
    public const ushort Ptr = 12;

    /// <summary>Text strings (DNS-SD: a service instance's key=value pairs).</summary>
    public const ushort Txt = 16;

    /// <summary>An IPv6 address.</summary>
    public const ushort Aaaa = 28;

    /// <summary>A service's host and port.</summary>
    public const ushort Srv = 33;

    /// <summary>The types a name has (mDNS: says a name has no IPv6 address, RFC 6762 §6.1).</summary>
    public const ushort Nsec = 47;

    /// <summary>Any type, in a question.</summary>
    public const ushort Any = 255;

    /// <summary>The Internet class.</summary>
    public const ushort InternetClass = 1;

    /// <summary>
    /// The top bit of a record's class: other caches drop what they hold for this name and type (RFC 6762 §10.2); of
    /// a question's class: the asker wants the answer sent to it alone (QU, RFC 6762 §5.4).
    /// </summary>
    public const ushort TopBit = 0x8000;
}
