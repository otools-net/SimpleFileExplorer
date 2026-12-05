using System.Net;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>A message to send, and where.</summary>
/// <param name="Packet">The message's bytes.</param>
/// <param name="Destination">The multicast group (<see cref="MdnsResponder.GroupEndPoint"/>), or the asker alone.
/// </param>
public sealed record MdnsReply(byte[] Packet, IPEndPoint Destination);
