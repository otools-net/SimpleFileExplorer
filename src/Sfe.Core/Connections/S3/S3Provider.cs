using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// A bucket of an S3-compatible storage (AWS S3, Backblaze B2, Wasabi, MinIO, Garage…): each person types the
/// service's address, the region, the bucket and an access key with its secret; nothing is set up on the SFE server.
/// Called over https only, through <see cref="OutboundPolicy"/> with a rule of any host whose address is checked when
/// connecting (this computer and its network only with <see cref="ConnectionOptions.AllowPrivateAddresses"/>), every
/// request signed with AWS Signature Version 4 by SFE's own code (no SDK: agents/docs/features/s3-connections.md).
/// </summary>
public sealed class S3Provider(OutboundPolicy outbound, SpooledUploads spools, TimeProvider clock) : IConnectionProvider
{
    /// <summary>The kind of S3 connections, as stored.</summary>
    public const string S3Kind = "s3";

    /// <summary>What a person types to connect.</summary>
    public static readonly SignInMethod Method = new(
        SignInKind.Password,
        [
            new("address", "Address of the service (https://…)", SignInFieldType.Address),
            new("region", "Region (us-east-1 if the service doesn't name one)"),
            new("bucket", "Bucket"),
            new("accessKey", "Access key ID"),
            new("secretKey", "Secret access key", SignInFieldType.Secret),
        ]
    );

    /// <inheritdoc/>
    public string Kind => S3Kind;

    /// <inheritdoc/>
    public string Name => "S3-compatible storage";

    /// <inheritdoc/>
    public string Icon => "storage";

    /// <summary>
    /// Uploads are taken in parts of any size, kept on the SFE server's disk until sent (in parts for large files);
    /// copies and moves inside the bucket are made by the service (a move being a copy, then a delete).
    /// </summary>
    public ProviderCapabilities Capabilities { get; } =
        new()
        {
            RangedReads = true,
            UploadsInParts = true,
            ServerSideCopy = true,
            ServerSideMove = true,
        };

    /// <inheritdoc/>
    public IReadOnlyList<SignInMethod> SignInMethods(ConnectionOptions options) => [Method];

    /// <summary>
    /// Checks what was typed, then lists one key of the bucket with it: the grant at once, or
    /// <see cref="RemoteErrorKind.Refused"/> saying what is wrong.
    /// </summary>
    public async Task<SignInStep> BeginSignInAsync(SignInStart start, CancellationToken cancellationToken)
    {
        if (start.Kind != SignInKind.Password)
            throw new RemoteStorageException(RemoteErrorKind.NotSupported, "S3 storages sign in with an access key.");
        var credentials = S3SignIn.CredentialsOf(start.Fields);
        using var http = outbound.CreateClient(RuleOf(start.Options));
        await S3SignIn.CheckAsync(new S3Api(http, credentials, clock), cancellationToken);
        var host = new Uri(credentials.Endpoint).IdnHost;
        var grant = new ConnectionGrant(
            credentials.Write(),
            $"{credentials.Bucket} on {host}",
            $"{host}/{credentials.Bucket}"
        );
        return new SignInStep(grant);
    }

    /// <inheritdoc/>
    public Task<ConnectionGrant> CompleteSignInAsync(
        SignInCompletion completion,
        CancellationToken cancellationToken
    ) => throw new RemoteStorageException(RemoteErrorKind.NotSupported, "S3 storages sign in in one step.");

    /// <inheritdoc/>
    public IRemoteStorage Open(string credentials, string rootPath, ConnectionOptions options) =>
        Open(credentials, rootPath, options, S3Limits.Default);

    /// <summary>The storage with other sizes and bounds (the tests' smaller ones).</summary>
    internal IRemoteStorage Open(string credentials, string rootPath, ConnectionOptions options, S3Limits limits)
    {
        var read = S3Credentials.Read(credentials);
        var http = outbound.CreateClient(RuleOf(options));
        return new S3Storage(new S3Api(http, read, clock), spools, http, rootPath, limits);
    }

    /// <inheritdoc/>
    public Task<ProviderTest> TestAsync(ConnectionOptions options, CancellationToken cancellationToken) =>
        Task.FromResult(
            new ProviderTest(
                true,
                "There is nothing to set up. To connect, each person types their storage's address, the bucket and "
                    + "an access key."
            )
        );

    /// <summary>Any host, its address checked when connecting.</summary>
    public static OutboundRule RuleOf(ConnectionOptions options) =>
        new([], options.AllowPrivateAddresses, options.AllowedHosts);
}
