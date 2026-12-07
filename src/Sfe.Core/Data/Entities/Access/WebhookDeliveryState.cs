namespace Otools.Net.Sfe.Core.Data;

/// <summary>Where a webhook's message stands (<see cref="WebhookDelivery"/>).</summary>
public enum WebhookDeliveryState
{
    /// <summary>Waiting for its first attempt or for the next one.</summary>
    Waiting,

    /// <summary>The receiver answered with a 2xx status.</summary>
    Delivered,

    /// <summary>Given up: every attempt failed, the receiver refused it, or the webhook was turned off.</summary>
    Failed,
}
