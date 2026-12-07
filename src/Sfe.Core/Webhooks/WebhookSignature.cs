using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// The signature of a message (Standard Webhooks, "symmetric" signatures): HMAC-SHA256 with the secret's key over
/// <c>{webhook-id}.{webhook-timestamp}.{body}</c>, in base64, after <c>v1,</c>. The receiver computes the same and
/// compares; the timestamp lets it refuse old messages (replays).
/// </summary>
public static class WebhookSignature
{
    /// <summary>The header carrying the message's id (the same on every attempt).</summary>
    public const string IdHeader = "webhook-id";

    /// <summary>The header carrying the time of the attempt, in seconds since 1970 (UTC).</summary>
    public const string TimestampHeader = "webhook-timestamp";

    /// <summary>The header carrying the signature.</summary>
    public const string SignatureHeader = "webhook-signature";

    /// <summary>The value of <see cref="SignatureHeader"/> for this message.</summary>
    public static string Sign(string secret, string messageId, long timestamp, string body)
    {
        var signed = $"{messageId}.{timestamp.ToString(CultureInfo.InvariantCulture)}.{body}";
        var mac = HMACSHA256.HashData(WebhookSecrets.KeyOf(secret), Encoding.UTF8.GetBytes(signed));
        return "v1," + Convert.ToBase64String(mac);
    }
}
