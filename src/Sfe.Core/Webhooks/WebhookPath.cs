namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>A path of the space a message may name, with where it really is when links lead elsewhere.</summary>
/// <param name="Relative">From the space's root, '/' separated.</param>
/// <param name="Real">Where it really is (links resolved), when that differs; folder rules must allow both.</param>
public sealed record WebhookPath(string Relative, string? Real = null);
