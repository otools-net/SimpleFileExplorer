namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>A message ready to send (<see cref="WebhookSender"/>).</summary>
/// <param name="Url">The webhook's address.</param>
/// <param name="Secret">The webhook's secret (<c>whsec_…</c>).</param>
/// <param name="MessageId">The message's id, the same on every attempt.</param>
/// <param name="Body">The JSON sent.</param>
public sealed record WebhookMessage(string Url, string Secret, string MessageId, string Body);
