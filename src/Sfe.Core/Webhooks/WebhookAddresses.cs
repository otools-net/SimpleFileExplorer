using System.Net;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// Where a webhook may point: the rules of connections typed by people (agents/docs/features/connection-providers.md,
/// "Outbound calls"): a host <c>Sfe:Connections:AllowedHosts</c> names (any when empty), and not this computer or its
/// network unless <c>Sfe:Connections:AllowPrivateAddresses</c>, checked again at each connection (DNS rebinding).
/// https only, except where the network may be called: a receiver there (Home Assistant, Gotify) often has no
/// certificate.
/// </summary>
public static class WebhookAddresses
{
    /// <summary>The rule a webhook's calls go through.</summary>
    public static OutboundRule RuleOf(ConnectionOptions options) =>
        new([], options.AllowPrivateAddresses, options.AllowedHosts, Http: options.AllowPrivateAddresses);

    /// <summary>The address typed, checked; <see cref="WebhookRefusedException"/> saying what is wrong.</summary>
    public static Uri Check(string? typed, ConnectionOptions options)
    {
        var text = typed?.Trim() ?? "";
        if (
            text.Length is 0 or > Webhook.MaxUrlLength
            || !Uri.TryCreate(text, UriKind.Absolute, out var address)
            || address.Scheme is not ("https" or "http")
        )
        {
            throw new WebhookRefusedException("Type the receiver's full address, starting with https://.");
        }
        if (address.UserInfo.Length > 0)
        {
            throw new WebhookRefusedException(
                "Leave the name and password out of the address: the receiver checks the signature instead."
            );
        }
        if (
            !options.AllowPrivateAddresses
            && IPAddress.TryParse(address.IdnHost, out var ip)
            && !OutboundPolicy.IsPublic(ip)
        )
        {
            throw new WebhookRefusedException(
                "This address is on the server's own computer or on its network. The server's administrators don't "
                    + "let the server call those addresses."
            );
        }
        if (!RuleOf(options).Allows(address))
            throw new WebhookRefusedException(RefusalOf(address));
        return address;
    }

    private static string RefusalOf(Uri address) =>
        address.Scheme == "http"
            ? "The address must start with https://. Plain http:// works only when the server's administrators let "
                + "the server call its own network."
            : $"The server's administrators don't let the server call {address.IdnHost}.";
}
