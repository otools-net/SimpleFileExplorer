using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.WebSecurity;

/// <summary>
/// The isolation headers of <see cref="SecurityHeaders"/> (audit B10): the app's windows and answers kept from other
/// sites, the Flash frame's files open to that frame of no origin, devices closed.
/// </summary>
[TestClass]
public sealed class IsolationHeadersTests
{
    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    [DataRow("/")]
    [DataRow("/api/v1/session")]
    [DataRow("/api/v1/files/raw?path=a.jpg")]
    [DataRow("/api/files/raw?path=a.jpg")]
    [DataRow("/api/v1/files/flash-links")]
    public async Task TheAppsAnswersStayWithTheApp(string url)
    {
        using var library = new TestLibrary();
        await using var factory = ApiClients.CreateFactory(library);
        using var visitor = ApiClients.Create(factory);

        using var answer = await visitor.GetAsync(url, Token);

        Assert.AreEqual("same-origin", Header(answer, "Cross-Origin-Opener-Policy"), url);
        Assert.AreEqual("same-origin", Header(answer, "Cross-Origin-Resource-Policy"), url);
        Assert.AreEqual(SecurityHeaders.PermissionsPolicy, Header(answer, "Permissions-Policy"), url);
    }

    [TestMethod]
    [DataRow("/flash/player.html")]
    [DataRow("/flash/player.js")]
    [DataRow("/flash/ruffle/ruffle.js")]
    [DataRow("/api/v1/files/flash/some-token/movie.swf")]
    [DataRow("/api/files/flash/some-token/movie.swf")]
    public async Task WhatTheFlashFrameLoadsIsOpenToIt(string url)
    {
        using var library = new TestLibrary();
        await using var factory = ApiClients.CreateFactory(library);
        using var visitor = ApiClients.Create(factory);

        using var answer = await visitor.GetAsync(url, Token);

        // The frame has no origin: to it, every answer of the app is another origin's.
        Assert.AreEqual("cross-origin", Header(answer, "Cross-Origin-Resource-Policy"), url);
        Assert.AreEqual(SecurityHeaders.PermissionsPolicy, Header(answer, "Permissions-Policy"), url);
    }

    [TestMethod]
    public async Task ADataServerOpensTheAnswersToTheAppsSite()
    {
        using var library = new TestLibrary();
        await using var factory = ApiClients.CreateFactory(library, settings =>
            settings["Sfe:DataServer"] = "https://files.example.com/api/v1/files/raw?path={encodedUrl}"
        );
        using var visitor = ApiClients.Create(factory);

        using var answer = await visitor.GetAsync("/api/v1/files/raw?path=a.jpg", Token);

        Assert.AreEqual("same-site", Header(answer, "Cross-Origin-Resource-Policy"));
        Assert.AreEqual("same-site", SecurityHeaders.ResourcePolicyFor("http://nas:8080"));
        Assert.AreEqual("same-origin", SecurityHeaders.ResourcePolicyFor(null));
    }

    [TestMethod]
    public void DevicesTheAppNeverUsesAreClosedButNotFullScreenNorPictureInPicture()
    {
        foreach (var device in new[] { "camera", "microphone", "geolocation", "payment", "usb" })
            StringAssert.Contains(SecurityHeaders.PermissionsPolicy, $"{device}=()");
        Assert.DoesNotContain("fullscreen", SecurityHeaders.PermissionsPolicy);
        Assert.DoesNotContain("picture-in-picture", SecurityHeaders.PermissionsPolicy);
    }

    private static string Header(HttpResponseMessage answer, string name) =>
        answer.Headers.TryGetValues(name, out var values) ? string.Join(',', values) : "(none)";
}
