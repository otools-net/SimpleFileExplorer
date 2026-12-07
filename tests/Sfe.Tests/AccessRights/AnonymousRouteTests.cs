using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.TokensAndLinks;

namespace Otools.Net.Sfe.Tests.AccessRights;

/// <summary>
/// The routes anyone may call without signing in, pinned both ways (as <see cref="AccessTokenRouteTests"/> pins the
/// session-only ones): a new anonymous route is a choice made here, with the reason, never an accident of a missing
/// right. Each of these checks its own secret or answers only what a stranger may know
/// (agents/docs/development/security.md).
/// </summary>
[TestClass]
public sealed class AnonymousRouteTests
{
    /// <summary>"METHOD pattern" of every anonymous route, and why it may be.</summary>
    private static readonly Dictionary<string, string> Anonymous = new(StringComparer.Ordinal)
    {
        ["ANY /api/{*path:nonfile}"] = "an unknown API path: 404, not the client's page",
        ["GET /branding.css"] = "the accent colour's style sheet, linked by every page: colours only",
        ["GET /health/live"] = "Docker's and Kubernetes' probe: one word (Healthy), nothing about the server",
        ["HEAD /health/live"] = "the same probe without its word",
        ["GET /health/ready"] = "the readiness probe: Healthy, Degraded or Unhealthy, kept 5 seconds",
        ["HEAD /health/ready"] = "the same probe without its word",
        ["GET /metrics"] = "Prometheus' page: off by default; its own token, or this computer only (404 otherwise)",
        ["ANY /dav/{**path}"] = "the network drive: checks its access token itself (Basic or Bearer, throttled), 401",
        ["GET /api/v1/branding/"] = "the server's name, colour and picture links: the sign-in page shows them",
        ["GET /api/v1/branding/logo"] = "the logo, on the sign-in page; checked when saved, served sandboxed",
        ["GET /api/v1/branding/background"] = "the sign-in page's picture, the same way",
        ["GET /api/v1/files/flash/{token}/{**entry}"] = "the Flash frame of no origin: the signed link is the key",
        ["GET /api/v1/files/shared/{token}/{**name}"] = "a share link: the signed token is the key",
        ["GET /api/v1/help/"] = "the help before sign-in (sign-in, setup pages); its own reader rule",
        ["GET /api/v1/help/files/{**path}"] = "the help's pages and pictures, same rule",
        ["GET /api/v1/installation/"] = "the installation page: answers only with the setup code or from this computer",
        ["GET /api/v1/installation/folders"] = "the installation page's folder picker, same gate",
        ["POST /api/v1/installation/check"] = "the installation page's checks, same gate",
        ["PUT /api/v1/installation/"] = "the installation page's save, same gate",
        ["GET /api/v1/migration/"] = "the update page; version and log only while due, with the code or a session",
        ["POST /api/v1/migration/"] = "starts the update: the setup code",
        ["POST /api/v1/migration/backup"] = "the update page's backup: the setup code",
        ["GET /api/v1/migration/backup/{token}"] = "that backup's one-time link",
        ["GET /api/v1/session/"] = "who is signed in (nobody: the sign-in page)",
        ["GET /api/v1/session/start"] = "fast sign-in: the link's token, from this computer",
        ["POST /api/v1/session/login"] = "signing in: throttled and rate-limited",
        ["POST /api/v1/session/guest"] = "a space's guests, when that space lets them in",
        ["POST /api/v1/session/logout"] = "signing out ends only the caller's own session",
        ["POST /api/v1/session/recovery"] = "a recovery code to the console: same answer for any name",
        ["POST /api/v1/session/recovery/complete"] = "that code and a new password",
        ["POST /api/v1/session/password-reset"] = "a reset code by e-mail: same answer for any name",
        ["POST /api/v1/session/password-reset/complete"] = "that code and a new password",
        ["GET /api/v1/session/sso/start"] = "single sign-on: sends the browser to the provider (rate-limited)",
        ["GET /api/v1/session/sso/callback"] =
            "the provider's answer: the state of this browser's cookie, checked tokens",
        ["POST /api/v1/session/second-step"] = "a sign-in's second step: the ticket of a right password and a code",
        ["POST /api/v1/session/passkey/options"] = "a passkey sign-in's challenge (rate-limited, once, 5 minutes)",
        ["POST /api/v1/session/passkey"] = "a passkey sign-in: the authenticator's signed answer, counted when wrong",
        ["POST /api/v1/session/second-step/passkey/options"] = "a passkey second step's challenge: needs the ticket",
        ["POST /api/v1/session/second-step/passkey"] = "a passkey second step: the ticket and the signed answer",
        ["POST /api/v1/session/tenant"] = "the space a guest or account works in, checked against its access",
        ["POST /api/v1/shared/open"] = "a public share's link: its token (throttled per address), then its password",
        ["GET /api/v1/shared/{id:long}"] = "a public share opened: its pass cookie is the key",
        ["GET /api/v1/shared/{id:long}/items"] = "a public share's listing: its pass cookie",
        ["GET /api/v1/shared/{id:long}/raw"] = "a public share's file: its pass cookie",
        ["GET /api/v1/shared/{id:long}/thumbnail"] = "a public share's previews: its pass cookie",
        ["GET /api/v1/shared/{id:long}/zip"] = "a public share's zip: its pass cookie",
        ["GET /api/v1/shared/{id:long}/epub/{book}/{**entry}"] = "a public share's book, read: its pass cookie",
        ["POST /api/v1/shared/{id:long}/uploads"] =
            "a file sent through a drop link: its pass cookie; the link's total, the owner's upload right",
        ["PUT /api/v1/shared/{id:long}/uploads/{uploadId:regex(^[0-9a-f]{{32}}$)}"] =
            "a chunk of that file: its pass cookie and the upload's random id, of this link only",
        ["POST /api/v1/shared/{id:long}/uploads/{uploadId:regex(^[0-9a-f]{{32}}$)}/finish"] =
            "that file put in the link's folder, a name taken kept as both: its pass cookie",
        ["DELETE /api/v1/shared/{id:long}/uploads/{uploadId:regex(^[0-9a-f]{{32}}$)}"] =
            "that file given up: its pass cookie",
        ["GET /api/v1/setup/"] = "the setup page; hosting only while the setup is open",
        ["POST /api/v1/setup/"] = "the first administrator: the setup code, or the setup link from this computer",
    };

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task OnlyTheRoutesChosenHereAnswerStrangers()
    {
        using var library = new TestLibrary();
        await using var factory = ApiClients.CreateFactory(library);
        (await ApiClients.SetUpAsync(factory, TestContext.CancellationToken)).Dispose();

        var anonymous = factory
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .SelectMany(e =>
                (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["ANY"]).Select(method =>
                    $"{method} {e.RoutePattern.RawText}"
                )
            )
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();
        var unexpected = anonymous.Where(route => !Anonymous.ContainsKey(route)).ToList();
        var gone = Anonymous.Keys.Where(route => !anonymous.Contains(route)).ToList();

        Assert.IsEmpty(unexpected, "Anonymous routes not chosen here:\n" + string.Join("\n", unexpected));
        Assert.IsEmpty(gone, "Routes listed here that are no longer anonymous:\n" + string.Join("\n", gone));
    }
}
