namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>A webhook refused as asked (its address, its events, too many), with the reason in a sentence.</summary>
public sealed class WebhookRefusedException(string message) : Exception(message);
