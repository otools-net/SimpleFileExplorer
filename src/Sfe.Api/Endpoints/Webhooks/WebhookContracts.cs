using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Webhooks;

namespace Otools.Net.Sfe.Api.Endpoints.Webhooks;

/// <summary>The webhooks of the space and what the page offers to make them.</summary>
/// <param name="Webhooks">The space's webhooks, oldest first (never their secrets).</param>
/// <param name="Events">The events a webhook may be made for.</param>
/// <param name="PlainHttp">
/// Addresses may start with <c>http://</c>: the server may call its own network
/// (<c>Sfe:Connections:AllowPrivateAddresses</c>); https only otherwise.
/// </param>
public sealed record WebhookList(IReadOnlyList<WebhookInfo> Webhooks, IReadOnlyList<string> Events, bool PlainHttp);

/// <summary>A webhook's new secret, shown this once.</summary>
/// <param name="Secret">The secret (<c>whsec_…</c>); the old one no longer signs.</param>
public sealed record WebhookSecret(string Secret);

/// <summary>The test message queued.</summary>
/// <param name="DeliveryId">The message, as the webhook's deliveries list it.</param>
public sealed record WebhookTestQueued(long DeliveryId);

/// <summary>What the webhooks' routes take from the container (none of it in the OpenAPI document).</summary>
internal sealed record WebhookServices(
    WebhookStore Store,
    WebhookOutbox Outbox,
    SettingLayers Settings,
    CurrentAccess Current,
    ILoggerFactory Loggers
);
