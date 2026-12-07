namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// Something that happened in a space, for its webhooks (<see cref="WebhookOutbox"/>): the message's <c>data</c> is
/// made for each webhook from what its account sees.
/// </summary>
/// <param name="TenantId">The space.</param>
/// <param name="Event">The event (<see cref="WebhookEvents"/>).</param>
/// <param name="Data">The message's <c>data</c> for a webhook whose account sees what <see cref="WebhookViewer"/>
/// says.</param>
public sealed record WebhookNews(int TenantId, string Event, Func<WebhookViewer, object> Data);
