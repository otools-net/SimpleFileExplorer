namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>A question of a DNS message.</summary>
/// <param name="Name">The name asked about, dotted, without the final dot.</param>
/// <param name="Type">The record type asked (<see cref="DnsTypes"/>).</param>
/// <param name="UnicastWanted">The QU bit: the asker wants the answer sent to it alone (RFC 6762 §5.4).</param>
public sealed record DnsQuestion(string Name, ushort Type, bool UnicastWanted = false);
