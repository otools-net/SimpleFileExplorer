using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// Signs a request with AWS Signature Version 4 in the <c>Authorization</c> header, as AWS's documentation of it
/// describes for S3: the canonical request (method, path as sent, sorted query, signed headers, the payload's hash),
/// the string to sign for the day, region and service <c>s3</c>, and a key derived from the secret by HMAC-SHA256.
/// Signed: <c>host</c>, <c>range</c> when present, and every <c>x-amz-*</c> header. The secret never travels.
/// </summary>
internal static class S3Signer
{
    /// <summary>The hash of an empty payload (a <c>GET</c>, <c>HEAD</c>, <c>DELETE</c>).</summary>
    public const string EmptyPayload = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

    /// <summary>A payload sent without its hash (files and parts: over https only, which SFE always uses).</summary>
    public const string UnsignedPayload = "UNSIGNED-PAYLOAD";

    private const string Algorithm = "AWS4-HMAC-SHA256";

    /// <summary>
    /// Adds <c>x-amz-date</c>, <c>x-amz-content-sha256</c> and the <c>Authorization</c> header to
    /// <paramref name="request"/>, whose query must already be in the canonical order (<see cref="S3Api"/> builds it
    /// so).
    /// </summary>
    public static void Sign(
        HttpRequestMessage request,
        S3Credentials credentials,
        string payloadHash,
        DateTimeOffset now
    )
    {
        var uri = request.RequestUri!;
        var time = now.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var day = time[..8];
        request.Headers.Host = uri.IsDefaultPort ? uri.IdnHost : $"{uri.IdnHost}:{uri.Port}";
        request.Headers.Remove("x-amz-date");
        request.Headers.Remove("x-amz-content-sha256");
        request.Headers.TryAddWithoutValidation("x-amz-date", time);
        request.Headers.TryAddWithoutValidation("x-amz-content-sha256", payloadHash);

        var headers = SignedHeaders(request);
        var names = string.Join(';', headers.Keys);
        var canonical = string.Join(
            '\n',
            request.Method.Method,
            uri.AbsolutePath,
            uri.Query.TrimStart('?'),
            string.Concat(headers.Select(h => $"{h.Key}:{h.Value}\n")),
            names,
            payloadHash
        );
        var scope = $"{day}/{credentials.Region}/s3/aws4_request";
        var toSign = string.Join('\n', Algorithm, time, scope, Hex(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))));
        var signature = Hex(HMACSHA256.HashData(SigningKey(credentials, day), Encoding.UTF8.GetBytes(toSign)));
        request.Headers.TryAddWithoutValidation(
            "Authorization",
            $"{Algorithm} Credential={credentials.AccessKey}/{scope}, SignedHeaders={names}, Signature={signature}"
        );
    }

    /// <summary>The lower-case hex SHA-256 of a payload sent whole (an XML body).</summary>
    public static string PayloadHash(byte[] payload) => Hex(SHA256.HashData(payload));

    /// <summary>The signed headers by lower-case name, in order, values trimmed and joined by commas.</summary>
    private static SortedDictionary<string, string> SignedHeaders(HttpRequestMessage request)
    {
        var signed = new SortedDictionary<string, string>(StringComparer.Ordinal) { ["host"] = request.Headers.Host! };
        foreach (var (name, values) in request.Headers)
        {
            var lower = name.ToLowerInvariant();
            if (lower.StartsWith("x-amz-", StringComparison.Ordinal) || lower == "range")
                signed[lower] = string.Join(',', values.Select(v => string.Join(' ', v.Split(' ', Blank)).Trim()));
        }
        return signed;
    }

    private const StringSplitOptions Blank = StringSplitOptions.RemoveEmptyEntries;

    private static byte[] SigningKey(S3Credentials credentials, string day)
    {
        var key = HMACSHA256.HashData(Encoding.UTF8.GetBytes("AWS4" + credentials.SecretKey), Bytes(day));
        key = HMACSHA256.HashData(key, Bytes(credentials.Region));
        key = HMACSHA256.HashData(key, Bytes("s3"));
        return HMACSHA256.HashData(key, Bytes("aws4_request"));
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static string Hex(byte[] bytes) => Convert.ToHexStringLower(bytes);
}
