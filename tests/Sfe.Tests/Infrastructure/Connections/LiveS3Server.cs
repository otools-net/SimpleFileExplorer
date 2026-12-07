using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.S3;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// The real S3 service the live tests call (<c>S3LiveTests</c>), named by the environment: <c>SFE_TEST_S3_ADDRESS</c>
/// (none: the tests are inconclusive), <c>SFE_TEST_S3_REGION</c>, <c>SFE_TEST_S3_BUCKET</c>,
/// <c>SFE_TEST_S3_ACCESS_KEY</c>, <c>SFE_TEST_S3_SECRET_KEY</c>, <c>SFE_TEST_S3_CERT</c> (the one certificate trusted
/// besides the system's), <c>SFE_TEST_S3_CREATE_BUCKET</c> (<c>1</c>: the bucket is made first). Started by
/// <c>agents/tools/s3-check/run.sh</c>.
/// </summary>
public static class LiveS3Server
{
    public static string? Address { get; } = Variable("ADDRESS");

    public static string Region { get; } = Variable("REGION") ?? "us-east-1";

    public static string Bucket { get; } = Variable("BUCKET") ?? "sfe-check";

    public static string AccessKey { get; } = Variable("ACCESS_KEY") ?? "";

    public static string SecretKey { get; } = Variable("SECRET_KEY") ?? "";

    public static S3Provider Provider(string spools) =>
        new(new OutboundPolicy(Transport), new SpooledUploads(spools), TimeProvider.System);

    public static SignInStart Start(string secretKey) =>
        new(
            SignInKind.Password,
            new ConnectionOptions(),
            null,
            "state",
            new Dictionary<string, string>
            {
                ["address"] = Address!,
                ["region"] = Region,
                ["bucket"] = Bucket,
                ["accessKey"] = AccessKey,
                ["secretKey"] = secretKey,
            }
        );

    /// <summary>Makes the bucket when <c>SFE_TEST_S3_CREATE_BUCKET</c> asks it (a server started empty).</summary>
    public static async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        if (Variable("CREATE_BUCKET") != "1")
            return;
        var credentials = new S3Credentials(Address!.TrimEnd('/'), Region, Bucket, AccessKey, SecretKey);
        using var http = new OutboundPolicy(Transport).CreateClient(new([], PrivateAddresses: true));
        var api = new S3Api(http, credentials, TimeProvider.System);
        using var made = await api.SendAsync(HttpMethod.Put, api.AddressOf(""), cancellationToken);
        if (!made.IsSuccessStatusCode && made.StatusCode != HttpStatusCode.Conflict)
            throw await S3Errors.FromAnswerAsync(made, cancellationToken);
    }

    /// <summary>
    /// The service's own transport, as <see cref="OutboundPolicy"/> makes it but for the address check (the servers
    /// are on this computer) and, with <c>SFE_TEST_S3_CERT</c>, trusting that certificate alone.
    /// </summary>
    public static SocketsHttpHandler Transport()
    {
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false };
        if (Variable("CERT") is { } file)
        {
            var trusted = X509CertificateLoader.LoadCertificateFromFile(file);
            handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
                errors == SslPolicyErrors.None
                || certificate is not null && certificate.GetCertHashString() == trusted.GetCertHashString();
        }
        return handler;
    }

    private static string? Variable(string name) =>
        Environment.GetEnvironmentVariable($"SFE_TEST_S3_{name}") is { Length: > 0 } value ? value : null;
}
