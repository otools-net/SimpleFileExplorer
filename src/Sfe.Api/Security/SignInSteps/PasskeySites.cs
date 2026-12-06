using System.Net;
using Otools.Net.Sfe.Core.Access.Passkeys;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// The site passkeys belong to (<see cref="PasskeyParty"/>), from the server's public address (System › Start-up), as
/// single sign-on's redirect: never from a request's Host header, which the sender chooses. Without a public address,
/// only a browser on the server's own computer at <c>localhost</c> may use them (WebAuthn takes <c>http</c> there).
/// Browsers allow passkeys only on https pages and on <c>localhost</c>, at a name (not an IP address).
/// </summary>
public static class PasskeySites
{
    /// <summary>Why passkeys can't be used without a public address, away from the server's own computer.</summary>
    public const string NoAddress =
        "Passkeys need the address that people use to open SFE. An administrator can set it under Administration › "
        + "System › Start-up. Until then, passkeys work only in a browser on the server's own computer, at localhost.";

    /// <summary>Why passkeys can't be used at a public address on http.</summary>
    public const string NotHttps =
        "Passkeys work only on https pages. SFE's public address starts with http, so browsers will refuse them.";

    /// <summary>Why passkeys can't be used at a public address that is an IP address.</summary>
    public const string IpAddress =
        "Passkeys need a name such as files.example.com in SFE's public address. Browsers refuse them at an IP "
        + "address.";

    /// <summary>The site for <paramref name="context"/>'s request, or why passkeys can't be used.</summary>
    public static (PasskeyParty? Party, string? Problem) Of(HttpContext context)
    {
        var address = context.RequestServices.GetRequiredService<SettingLayers>().ServerLevel().PublicAddress;
        if (PublicAddresses.IsAddress(address))
            return FromAddress(new Uri(address!.Trim()));
        return IsOwnComputer(context)
            ? (new PasskeyParty("localhost", $"{context.Request.Scheme}://{context.Request.Host.Value}"), null)
            : (null, NoAddress);
    }

    private static (PasskeyParty?, string?) FromAddress(Uri address)
    {
        if (address.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6)
            return (null, IpAddress);
        var host = address.IdnHost.ToLowerInvariant();
        if (address.Scheme != Uri.UriSchemeHttps && host != "localhost")
            return (null, NotHttps);
        // As browsers write an origin: the host in ASCII (punycode), the port only when it isn't the scheme's own.
        var port = address.IsDefaultPort ? string.Empty : $":{address.Port}";
        return (new PasskeyParty(host, $"{address.Scheme}://{host}{port}"), null);
    }

    /// <summary>A browser at <c>localhost</c>, connected from the server's own computer.</summary>
    private static bool IsOwnComputer(HttpContext context) =>
        string.Equals(context.Request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase)
        && context.Connection.RemoteIpAddress is { } remote
        && IPAddress.IsLoopback(remote);
}
