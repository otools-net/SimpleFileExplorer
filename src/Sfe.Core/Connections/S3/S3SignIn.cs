namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// An S3 sign-in: what was typed, checked before any call (<see cref="CredentialsOf"/>), then one listing of the bucket
/// with it (<see cref="CheckAsync"/>), each failure said as what to change.
/// </summary>
internal static class S3SignIn
{
    /// <summary>The credentials typed; <see cref="RemoteErrorKind.Refused"/> saying which field is wrong.</summary>
    public static S3Credentials CredentialsOf(IReadOnlyDictionary<string, string> fields)
    {
        string Field(string id) => fields.GetValueOrDefault(id)?.Trim() ?? "";

        var endpoint = S3Credentials.EndpointOf(Field("address"))
            ?? throw Refused(
                "The address must be the service's address, starting with https:// and without a folder, "
                    + "a name or a password in it."
            );
        var region = Field("region");
        if (!S3Credentials.IsRegion(region))
            throw Refused("Type the region as the service names it, such as us-east-1.");
        var bucket = Field("bucket");
        if (!S3Credentials.IsBucket(bucket))
            throw Refused("Type the bucket's name. It can hold only letters, digits, dots, hyphens and underscores.");
        var (accessKey, secretKey) = (Field("accessKey"), fields.GetValueOrDefault("secretKey") ?? "");
        if (accessKey.Length == 0 || secretKey.Length == 0)
            throw Refused("Type the access key ID and the secret access key.");
        return new S3Credentials(endpoint.AbsoluteUri.TrimEnd('/'), region, bucket, accessKey, secretKey);
    }

    /// <summary>
    /// Lists one key of the bucket: the key may read it; <see cref="RemoteErrorKind.Refused"/> saying what is wrong
    /// otherwise (the key, the bucket, the region), other failures as they are.
    /// </summary>
    public static async Task CheckAsync(S3Api api, CancellationToken cancellationToken)
    {
        var query = new Dictionary<string, string> { ["list-type"] = "2", ["max-keys"] = "1" };
        using var response = await api.SendAsync(HttpMethod.Get, api.AddressOf("", query), cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            await S3Api.XmlOfAsync(response, cancellationToken);
            return;
        }
        var error = await S3Errors.FromAnswerAsync(response, cancellationToken);
        var region = S3Errors.RegionOf(response);
        throw error.Kind switch
        {
            RemoteErrorKind.CredentialsEnded => Refused(
                "The storage refused the access key ID or the secret access key."
            ),
            RemoteErrorKind.NotFound => Refused("The storage has no bucket of that name."),
            _ when S3Errors.IsOtherRegion(error) && S3Credentials.IsRegion(region) => Refused(
                $"The bucket is in the region {region}. Type that region instead."
            ),
            _ when S3Errors.IsOtherRegion(error) => Refused(
                "The bucket is in another region. Type the region that the service shows for the bucket."
            ),
            // Some services (Garage) answer a wrong secret as any refusal.
            RemoteErrorKind.Refused => Refused(
                "The storage refused that key. Check the access key ID and the secret access key, and check that "
                    + "the key is allowed to list the bucket's files."
            ),
            _ => error,
        };
    }

    private static RemoteStorageException Refused(string message) => new(RemoteErrorKind.Refused, message);
}
