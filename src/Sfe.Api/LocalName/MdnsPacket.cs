using System.Net;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>A packet received on the mDNS port.</summary>
/// <param name="Data">Its bytes.</param>
/// <param name="Source">Who sent it.</param>
/// <param name="InterfaceIndex">The IPv4 index of the card it came in on.</param>
public sealed record MdnsPacket(byte[] Data, IPEndPoint Source, int InterfaceIndex);
