using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.SigningIn;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Sessions as rows (audit B6, <see cref="SessionRows"/>): each sign-in makes one, signing out removes it and its
/// cookie stops working even when copied; a session whose row is gone is refused; a cookie made before the rows adopts
/// one.
/// </summary>
[TestClass]
public sealed class SessionRowTests
{
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        (await ApiClients.SetUpAsync(_factory, Token)).Dispose();
    }

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _factory.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task ASignInMakesARowAndSigningOutEndsItsCookieEvenCopied()
    {
        var (browser, cookie) = await SignInAsync(
            "Mozilla/5.0 (X11; Linux x86_64; rv:140.0) Gecko/20100101 Firefox/140.0"
        );
        var rows = await RowsAsync();
        using (await browser.PostAsync($"{V1}/session/logout", null, Token)) { }

        Assert.IsTrue(rows.Any(r => r.Browser == "Firefox on Linux"), string.Join(", ", rows.Select(r => r.Browser)));
        Assert.AreEqual(HttpStatusCode.Unauthorized, await WithCookieAsync(cookie), "A copy of the cookie is refused");
        Assert.HasCount(rows.Count - 1, await RowsAsync());
    }

    [TestMethod]
    public async Task ASessionWhoseRowIsGoneIsRefused()
    {
        var (browser, _) = await SignInAsync(null);
        var userId = await AdminIdAsync();

        await _factory.Services.GetRequiredService<SessionRows>().EndAllAsync(userId, null, Token);
        using var answer = await browser.GetAsync($"{V1}/config", Token);

        Assert.AreEqual(HttpStatusCode.Unauthorized, answer.StatusCode);
    }

    [TestMethod]
    public async Task ACookieMadeBeforeTheRowsAdoptsOne()
    {
        var (_, cookie) = await SignInAsync(null);
        var userId = await AdminIdAsync();
        var user = (await _factory.Services.GetRequiredService<AccessService>().GetSessionUserAsync(userId, Token))!;
        var before = (await RowsAsync()).Count;
        // A 2.0 cookie: the same claims, without the session's row.
        var options = _factory
            .Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var identity = new ClaimsIdentity(
            [
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId.ToString(System.Globalization.CultureInfo.InvariantCulture)
                ),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim(SfeSession.StampClaim, user.SecurityStamp),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme
        );
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) },
            CookieAuthenticationDefaults.AuthenticationScheme
        );
        var old = cookie with { Value = options.TicketDataFormat.Protect(ticket) };

        Assert.AreEqual(HttpStatusCode.OK, await WithCookieAsync(old));
        Assert.HasCount(before + 1, await RowsAsync());
    }

    [TestMethod]
    [DataRow(
        "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile/15E148 Safari/604.1",
        "Safari on iPhone"
    )]
    [DataRow(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/140.0 Safari/537.36 Edg/140.0",
        "Edge on Windows"
    )]
    [DataRow(
        "Mozilla/5.0 (Linux; Android 15) AppleWebKit/537.36 Chrome/140.0 Mobile Safari/537.36",
        "Chrome on Android"
    )]
    [DataRow("curl/8.10.1", "curl")]
    [DataRow("", null)]
    public void ABrowserIsToldInAFewWords(string userAgent, string? expected)
    {
        Assert.AreEqual(expected, BrowserNames.Describe(userAgent));
    }

    private sealed record Cookie(string Name, string Value);

    private async Task<(HttpClient Browser, Cookie Cookie)> SignInAsync(string? userAgent)
    {
        var browser = ApiClients.Create(_factory);
        _disposables.Add(browser);
        if (userAgent is not null)
            browser.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", userAgent);
        using var answer = await browser.PostAsJsonAsync(
            $"{V1}/session/login",
            new SignInRequest(ApiClients.AdminName, ApiClients.AdminPassword),
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, answer.StatusCode);
        var set = answer
            .Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith(SfeSession.CookieName, StringComparison.Ordinal));
        var pair = set.Split(';')[0];
        return (browser, new Cookie(pair[..pair.IndexOf('=')], pair[(pair.IndexOf('=') + 1)..]));
    }

    private async Task<HttpStatusCode> WithCookieAsync(Cookie cookie)
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add(RequestGuard.Header, "1");
        client.DefaultRequestHeaders.Add("Cookie", $"{cookie.Name}={cookie.Value}");
        using var answer = await client.GetAsync($"{V1}/config", Token);
        return answer.StatusCode;
    }

    private async Task<int> AdminIdAsync() =>
        (await _factory.Services.GetRequiredService<AccessService>().GetUsersAsync(null, Token)).Single().Id;

    private async Task<IReadOnlyList<SessionInfoRow>> RowsAsync() =>
        await _factory.Services.GetRequiredService<SessionStore>().ListAsync(await AdminIdAsync(), Token);
}
