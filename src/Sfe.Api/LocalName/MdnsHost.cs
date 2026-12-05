namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>What the responder announces: the name, where SFE answers, and the cards it answers on.</summary>
/// <param name="Name">The name's single label (<c>sfe</c> for <c>sfe.local</c>), lower case.</param>
/// <param name="Scheme"><c>http</c> or <c>https</c>: the DNS-SD service type is <c>_http._tcp</c> or
/// <c>_https._tcp</c>.</param>
/// <param name="Port">The port SFE listens on.</param>
/// <param name="Interfaces">The network cards with a private address SFE listens on.</param>
public sealed record MdnsHost(string Name, string Scheme, int Port, IReadOnlyList<MdnsInterface> Interfaces)
{
    /// <summary>The announced name, <c>sfe.local</c>.</summary>
    public string HostName => $"{Name}.local";

    /// <summary>The DNS-SD service type browsed by apps (RFC 6763 §7), <c>_http._tcp.local</c>.</summary>
    public string ServiceType => $"_{Scheme}._tcp.local";

    /// <summary>The service instance's name (RFC 6763 §4.1), as apps list it: <c>SFE (sfe)._http._tcp.local</c>.
    /// </summary>
    public string InstanceName => $"SFE ({Name}).{ServiceType}";

    /// <summary>The address a browser opens, <c>http://sfe.local:5080</c>.</summary>
    public string Origin => $"{Scheme}://{HostName}:{Port}";
}
