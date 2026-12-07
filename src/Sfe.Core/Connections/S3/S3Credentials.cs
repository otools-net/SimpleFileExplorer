using System.Text.Json;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// What an S3 connection keeps (protected, as every connection's credentials): the service's address as typed and
/// checked (<see cref="EndpointOf"/>), the region the requests are signed for, the bucket, and the access key with its
/// secret. The secret never leaves the server: requests carry a signature made with it (<see cref="S3Signer"/>).
/// </summary>
/// <param name="Endpoint">The service's address (<c>https://s3.eu-west-3.amazonaws.com</c>, a MinIO's…).</param>
/// <param name="Region">The region the requests are signed for (<c>us-east-1</c>, <c>garage</c>…).</param>
/// <param name="Bucket">The bucket the connection reaches.</param>
/// <param name="AccessKey">The access key's id.</param>
/// <param name="SecretKey">The access key's secret.</param>
internal sealed partial record S3Credentials(
    string Endpoint,
    string Region,
    string Bucket,
    string AccessKey,
    string SecretKey
)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Objects are addressed as <c>bucket.host</c> (AWS's own way) rather than <c>host/bucket</c>: on AWS only, and
    /// for a bucket name a certificate's <c>*.host</c> covers (no dot). Every other service takes the bucket in the
    /// path, which they all accept.
    /// </summary>
    public bool VirtualHosted =>
        new Uri(Endpoint).IdnHost.EndsWith(".amazonaws.com", StringComparison.OrdinalIgnoreCase)
        && DnsBucket().IsMatch(Bucket);

    /// <summary>The address the objects' keys are added to, ending in <c>/</c>.</summary>
    public Uri BucketAddress
    {
        get
        {
            var endpoint = new Uri(Endpoint);
            var port = endpoint.IsDefaultPort ? "" : $":{endpoint.Port}";
            return VirtualHosted
                ? new Uri($"https://{Bucket}.{endpoint.IdnHost}{port}/")
                : new Uri($"https://{endpoint.IdnHost}{port}/{Uri.EscapeDataString(Bucket)}/");
        }
    }

    public string Write() => JsonSerializer.Serialize(this, Json);

    public static S3Credentials Read(string text)
    {
        try
        {
            if (JsonSerializer.Deserialize<S3Credentials>(text, Json) is { Endpoint.Length: > 0 } credentials)
                return credentials;
        }
        catch (JsonException) { }
        throw new RemoteStorageException(RemoteErrorKind.CredentialsEnded, "The connection's sign-in can't be read.");
    }

    /// <summary>
    /// The address typed, as SFE calls it: absolute, https, a host and nothing else (no name or password, no path, no
    /// query or fragment); null when it isn't one.
    /// </summary>
    public static Uri? EndpointOf(string? typed)
    {
        if (!Uri.TryCreate(typed?.Trim(), UriKind.Absolute, out var address))
            return null;
        if (address.Scheme != Uri.UriSchemeHttps || address.UserInfo.Length > 0 || address.Host.Length == 0)
            return null;
        var onlyHost = address.AbsolutePath == "/" && address.Query.Length == 0 && address.Fragment.Length == 0;
        return onlyHost ? new Uri(address.GetLeftPart(UriPartial.Authority)) : null;
    }

    /// <summary>A region's name as services spell them: letters, digits, <c>-</c> and <c>_</c>.</summary>
    public static bool IsRegion(string? region) => region is not null && RegionName().IsMatch(region);

    /// <summary>
    /// A bucket's name any service could hold: 1 to 255 letters, digits, <c>.</c>, <c>-</c> or <c>_</c> (the service
    /// says when its own rules are stricter).
    /// </summary>
    public static bool IsBucket(string? bucket) =>
        bucket is not null && BucketName().IsMatch(bucket) && bucket is not ("." or "..");

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]$")]
    private static partial Regex DnsBucket();

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex RegionName();

    [GeneratedRegex("^[A-Za-z0-9._-]{1,255}$")]
    private static partial Regex BucketName();
}
