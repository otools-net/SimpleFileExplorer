using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Connections.Outbound;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// A browser signing in with the single sign-on provider of a test server: it keeps its cookies and stops at each
/// redirect, so a test sees where SFE sends it (<see cref="FakeOidcProvider"/> plays the provider).
/// </summary>
public sealed class SingleSignOnBrowser : IDisposable
{
    /// <summary>The public address of the test servers (their requests come to <c>localhost</c>).</summary>
    public const string PublicAddress = "http://localhost";

    /// <param name="factory">The test server.</param>
    /// <param name="address">The browser's network address (each has its own sign-in rate limit); null for the test
    /// server's own.</param>
    public SingleSignOnBrowser(WebApplicationFactory<Program> factory, string? address = null)
    {
        Client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false }
        );
        Client.DefaultRequestHeaders.Add(RequestGuard.Header, "1");
        if (address is not null)
            Client.DefaultRequestHeaders.Add(ApiClients.AddressHeader, address);
    }

    /// <summary>The browser's client (its cookies kept, no redirect followed).</summary>
    public HttpClient Client { get; }

    /// <summary>
    /// A test server with single sign-on on, its provider <paramref name="provider"/>, accounts created at first
    /// sign-in unless <paramref name="configure"/> says otherwise.
    /// </summary>
    public static WebApplicationFactory<Program> Factory(
        TestLibrary library,
        FakeOidcProvider provider,
        Action<IDictionary<string, string?>>? configure = null
    ) =>
        ApiClients
            .CreateFactory(library, settings =>
            {
                settings["Sfe:PublicAddress"] = PublicAddress;
                settings["Sfe:SingleSignOn:Enabled"] = "true";
                settings["Sfe:SingleSignOn:Name"] = "Fake ID";
                settings["Sfe:SingleSignOn:Issuer"] = FakeOidcProvider.Issuer;
                settings["Sfe:SingleSignOn:ClientId"] = FakeOidcProvider.ClientId;
                settings["Sfe:SingleSignOn:ClientSecret"] = FakeOidcProvider.Secret;
                settings["Sfe:SingleSignOn:GroupsClaim"] = "groups";
                settings["Sfe:SingleSignOn:CreateAccounts"] = "true";
                configure?.Invoke(settings);
            })
            .WithWebHostBuilder(builder =>
                builder.ConfigureServices(services => services.AddSingleton(new OutboundPolicy(() => provider)))
            );

    /// <summary>The button pressed: where SFE sends the browser (the provider's sign-in page).</summary>
    public async Task<Uri> StartAsync(string query, CancellationToken cancellationToken)
    {
        using var response = await Client.GetAsync($"{ApiPaths.V1}/session/sso/start{query}", cancellationToken);
        Assert.AreEqual(
            HttpStatusCode.Redirect,
            response.StatusCode,
            await response.Content.ReadAsStringAsync(cancellationToken)
        );
        return response.Headers.Location!;
    }

    /// <summary>The provider's redirect followed: where SFE sends the browser then.</summary>
    public async Task<string> CallbackAsync(string query, CancellationToken cancellationToken)
    {
        using var response = await Client.GetAsync($"/api/session/sso/callback{query}", cancellationToken);
        Assert.AreEqual(
            HttpStatusCode.Redirect,
            response.StatusCode,
            await response.Content.ReadAsStringAsync(cancellationToken)
        );
        return response.Headers.Location!.OriginalString;
    }

    /// <summary>
    /// A whole sign-in of <paramref name="person"/> (the provider's tokens changed by <paramref name="tweaks"/>): where
    /// SFE sends the browser at the end (the app's page, or <c>/login?sso=…</c>).
    /// </summary>
    public async Task<string> SignInAsync(
        FakeOidcProvider provider,
        FakePerson person,
        CancellationToken cancellationToken,
        TokenTweaks? tweaks = null,
        string start = "?return=/browse"
    )
    {
        var authorization = await StartAsync(start, cancellationToken);
        var code = provider.Authorize(authorization, person, tweaks);
        return await CallbackAsync($"?code={code}&state={StateOf(authorization)}", cancellationToken);
    }

    /// <summary>The state SFE sent to the provider.</summary>
    public static string StateOf(Uri authorization) => QueryHelpers.ParseQuery(authorization.Query)["state"].ToString();

    public void Dispose() => Client.Dispose();
}
