namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// The records announced for a host on one card: its address (A) and that it has no other (NSEC, RFC 6762 §6.1), and
/// its DNS-SD service (RFC 6763: PTR from the type to the instance, SRV for host and port, an empty TXT, and the type
/// in the list of services, §9). Times to live are those RFC 6762 §10 recommends.
/// </summary>
public static class MdnsRecords
{
    /// <summary>How long the records naming a host are kept: two minutes.</summary>
    public const uint HostTtl = 120;

    /// <summary>How long the other records are kept: 75 minutes.</summary>
    public const uint OtherTtl = 4500;

    /// <summary>The name listing the service types of the network (RFC 6763 §9).</summary>
    public const string ServicesName = "_services._dns-sd._udp.local";

    private const ushort Unique = DnsTypes.InternetClass | DnsTypes.TopBit;

    /// <summary>The host's address on <paramref name="via"/>.</summary>
    public static DnsRecord Address(MdnsHost host, MdnsInterface via) =>
        new(host.HostName, DnsTypes.A, Unique, HostTtl, via.Address.GetAddressBytes());

    /// <summary>The host has an IPv4 address and nothing else: an IPv6 question gets a quick "none".</summary>
    public static DnsRecord NoOtherAddress(MdnsHost host)
    {
        // Next name = the name itself (RFC 6762 §6.1), then the type bitmap: window 0, one byte, bit 1 = A.
        byte[] bitmap = [0, 1, 0x40];
        return new(host.HostName, DnsTypes.Nsec, Unique, HostTtl, [.. DnsWriter.Name(host.HostName), .. bitmap]);
    }

    /// <summary>The service type points to SFE's instance.</summary>
    public static DnsRecord ServicePointer(MdnsHost host) =>
        new(host.ServiceType, DnsTypes.Ptr, DnsTypes.InternetClass, OtherTtl, DnsWriter.Name(host.InstanceName));

    /// <summary>SFE's instance is on the host, at its port (priority and weight 0).</summary>
    public static DnsRecord ServiceLocation(MdnsHost host)
    {
        byte[] data =
        [
            .. DnsWriter.UInt16(0),
            .. DnsWriter.UInt16(0),
            .. DnsWriter.UInt16((ushort)host.Port),
            .. DnsWriter.Name(host.HostName),
        ];
        return new(host.InstanceName, DnsTypes.Srv, Unique, HostTtl, data);
    }

    /// <summary>The instance's TXT record: one empty string, as RFC 6763 §6.1 asks when there is nothing to say.
    /// </summary>
    public static DnsRecord ServiceText(MdnsHost host) => new(host.InstanceName, DnsTypes.Txt, Unique, OtherTtl, [0]);

    /// <summary>The list of the network's service types holds SFE's.</summary>
    public static DnsRecord ServiceTypeListed(MdnsHost host) =>
        new(ServicesName, DnsTypes.Ptr, DnsTypes.InternetClass, OtherTtl, DnsWriter.Name(host.ServiceType));

    /// <summary>Every record of the host on <paramref name="via"/>, as announced (RFC 6762 §8.3).</summary>
    public static IReadOnlyList<DnsRecord> All(MdnsHost host, MdnsInterface via) =>
        [
            Address(host, via),
            ServiceLocation(host),
            ServiceText(host),
            ServicePointer(host),
            ServiceTypeListed(host),
            NoOtherAddress(host),
        ];
}
