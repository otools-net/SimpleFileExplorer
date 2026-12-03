using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Nextcloud;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// The real WebDAV server or Nextcloud the live tests call (<c>WebDavLiveTests</c>, <c>NextcloudLiveTests</c>), named
/// by the environment: <c>SFE_TEST_WEBDAV_ADDRESS</c> (none: the tests are inconclusive), <c>SFE_TEST_WEBDAV_KIND</c>
/// (<c>webdav</c> or <c>nextcloud</c>), <c>SFE_TEST_WEBDAV_NAME</c> / <c>_PASSWORD</c> (<c>ann</c> /
/// <c>pass word:1</c>), <c>SFE_TEST_WEBDAV_CERT</c> (the one certificate trusted besides the system's). Started by
/// <c>agents/tools/webdav-check/run.sh</c> and <c>agents/tools/nextcloud-check/run.sh</c>.
/// </summary>
public static class LiveWebDavServer
{
    public static string? Address { get; } = Environment.GetEnvironmentVariable("SFE_TEST_WEBDAV_ADDRESS");

    public static string Kind { get; } =
        Environment.GetEnvironmentVariable("SFE_TEST_WEBDAV_KIND") is { Length: > 0 } kind
            ? kind
            : WebDavProvider.WebDavKind;

    public static string Name { get; } = Environment.GetEnvironmentVariable("SFE_TEST_WEBDAV_NAME") ?? "ann";

    public static string Password { get; } =
        Environment.GetEnvironmentVariable("SFE_TEST_WEBDAV_PASSWORD") ?? "pass word:1";

    public static bool IsNextcloud => Kind == NextcloudProvider.NextcloudKind;

    /// <summary>The provider of <see cref="Kind"/>, its uploads' parts in <paramref name="spools"/>.</summary>
    public static IConnectionProvider Provider(string spools)
    {
        var outbound = new OutboundPolicy(Transport);
        return IsNextcloud
            ? new NextcloudProvider(outbound, new SpooledUploads(spools))
            : new WebDavProvider(outbound, new SpooledUploads(spools));
    }

    public static SignInStart Start(string password) =>
        new(
            SignInKind.Password,
            new ConnectionOptions(),
            null,
            "state",
            new Dictionary<string, string>
            {
                ["address"] = Address!,
                ["name"] = Name,
                ["password"] = password,
            }
        );

    /// <summary>
    /// The servers' own transport, as <see cref="OutboundPolicy"/> makes it but for the address check (the servers are
    /// on this computer) and, with <c>SFE_TEST_WEBDAV_CERT</c>, trusting that certificate alone.
    /// </summary>
    public static SocketsHttpHandler Transport()
    {
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false };
        if (Environment.GetEnvironmentVariable("SFE_TEST_WEBDAV_CERT") is { Length: > 0 } file)
        {
            var trusted = X509CertificateLoader.LoadCertificateFromFile(file);
            handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
                errors == SslPolicyErrors.None
                || certificate is not null && certificate.GetCertHashString() == trusted.GetCertHashString();
        }
        return handler;
    }
}
