using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Core.Branding;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Branding;

/// <summary>
/// <c>api/branding</c>: the server's name and accent colour (server settings), its logo and sign-in picture (files
/// beside the settings), read by anyone, set by the server's administrators only.
/// </summary>
[TestClass]
public sealed class BrandingRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private TestLibrary _library = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        SqliteConnection.ClearAllPools();
        _library.Dispose();
    }

    [TestMethod]
    public async Task WithoutBrandingSfesOwnShowsAndTheReadsAnswerBeforeTheSetup()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        using var visitor = ApiClients.Create(factory);

        var view = await visitor.GetFromJsonAsync<BrandingView>($"{V1}/branding", Json, Cancel);
        using var css = await visitor.GetAsync("/branding.css", Cancel);
        using var logo = await visitor.GetAsync($"{V1}/branding/logo", Cancel);
        using var config = await visitor.GetAsync($"{V1}/config", Cancel);

        Assert.AreEqual(new BrandingView(null, null, null, null), view);
        Assert.AreEqual(HttpStatusCode.OK, css.StatusCode);
        Assert.AreEqual("text/css", css.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("--accent", await css.Content.ReadAsStringAsync(Cancel));
        Assert.AreEqual(HttpStatusCode.NotFound, logo.StatusCode);
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, config.StatusCode, "the setup is still due");
    }

    [TestMethod]
    public async Task TheNameAndColourAreServerSettingsTheStyleSheetCarriesTheShades()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        using var visitor = ApiClients.Create(factory);

        using var saved = await SaveAsync(
            admin,
            new() { ["branding.name"] = "  Family photos ", ["branding.accent"] = "#1A237E" }
        );
        var view = await visitor.GetFromJsonAsync<BrandingView>($"{V1}/branding", Json, Cancel);
        using var css = await visitor.GetAsync("/branding.css", Cancel);
        var text = await css.Content.ReadAsStringAsync(Cancel);
        using var again = new HttpRequestMessage(HttpMethod.Get, "/branding.css");
        again.Headers.IfNoneMatch.Add(css.Headers.ETag!);
        using var unchanged = await visitor.SendAsync(again, Cancel);

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode, await saved.Content.ReadAsStringAsync(Cancel));
        Assert.AreEqual("Family photos", view!.Name);
        Assert.AreEqual(
            ("#1a237e", "#5a61a2", "#1a237e"),
            (view.Accent!.Chosen, view.Accent.Dark.Color, view.Accent.Light.Color)
        );
        StringAssert.Contains(text, ":root:root { --accent: #5a61a2; --accent-contrast: #ffffff; }");
        StringAssert.Contains(
            text,
            ":root:root[data-theme='light'] { --accent: #1a237e; --accent-contrast: #ffffff; }"
        );
        Assert.AreEqual("no-cache", css.Headers.CacheControl?.ToString());
        Assert.AreEqual(HttpStatusCode.NotModified, unchanged.StatusCode);
    }

    [TestMethod]
    public async Task ANameTooLongOrOnTwoLinesAndAWordForAColourAreRefused()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        using var longName = await SaveAsync(admin, new() { ["branding.name"] = new string('n', 41) });
        using var twoLines = await SaveAsync(admin, new() { ["branding.name"] = "Two\nlines" });
        using var word = await SaveAsync(admin, new() { ["branding.accent"] = "red;}body{display:none" });

        Assert.AreEqual(HttpStatusCode.BadRequest, longName.StatusCode);
        StringAssert.Contains(await longName.Content.ReadAsStringAsync(Cancel), "up to 40 characters");
        Assert.AreEqual(HttpStatusCode.BadRequest, twoLines.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, word.StatusCode);
        StringAssert.Contains(await word.Content.ReadAsStringAsync(Cancel), "branding.accent");
    }

    [TestMethod]
    public async Task ALogoIsSavedServedSafelyAndRemoved()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        using var visitor = ApiClients.Create(factory);
        var png = BrandingPictures.Png(128, 64);

        using var put = await PutAsync(admin, "logo", png, "text/html");
        var view = (await put.Content.ReadFromJsonAsync<BrandingView>(Json, Cancel))!;
        using var served = await visitor.GetAsync(view.Logo, Cancel);
        var bytes = await served.Content.ReadAsByteArrayAsync(Cancel);
        using var unversioned = await visitor.GetAsync($"{V1}/branding/logo", Cancel);
        var folder = factory.Services.GetRequiredService<BrandingImages>().Folder;
        var kept = Directory.GetFiles(folder).Select(Path.GetFileName).ToList();
        using var removed = await admin.DeleteAsync($"{V1}/branding/logo", Cancel);
        using var gone = await visitor.GetAsync($"{V1}/branding/logo", Cancel);

        Assert.AreEqual(HttpStatusCode.OK, put.StatusCode);
        StringAssert.StartsWith(view.Logo, "api/v1/branding/logo?v=");
        Assert.IsNull(view.Background);
        Assert.AreEqual(
            "image/png",
            served.Content.Headers.ContentType?.MediaType,
            "the type of its bytes, not sent's"
        );
        CollectionAssert.AreEqual(png, bytes);
        Assert.AreEqual("nosniff", served.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.AreEqual(SecurityHeaders.FilePolicy, served.Headers.GetValues("Content-Security-Policy").Single());
        StringAssert.Contains(served.Headers.CacheControl?.ToString(), "immutable");
        Assert.AreEqual("no-cache", unversioned.Headers.CacheControl?.ToString());
        CollectionAssert.AreEqual(new[] { "logo.png" }, kept);
        Assert.AreEqual(HttpStatusCode.OK, removed.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [TestMethod]
    public async Task ANewPictureReplacesTheOldOneWhateverItsFormat()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        using var first = await PutAsync(admin, "background", BrandingPictures.Png(800, 600), "image/png");
        using var second = await PutAsync(admin, "background", BrandingPictures.WebP(1920, 1080), "image/webp");
        var folder = factory.Services.GetRequiredService<BrandingImages>().Folder;
        using var served = await admin.GetAsync($"{V1}/branding/background", Cancel);

        Assert.AreEqual((HttpStatusCode.OK, HttpStatusCode.OK), (first.StatusCode, second.StatusCode));
        CollectionAssert.AreEqual(
            new[] { "background.webp" },
            Directory.GetFiles(folder).Select(Path.GetFileName).ToList()
        );
        Assert.AreEqual("image/webp", served.Content.Headers.ContentType?.MediaType);
    }

    [TestMethod]
    public async Task AnSvgOrATooLargePictureIsRefusedAndTheOldOneKept()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        using var first = await PutAsync(admin, "logo", BrandingPictures.Png(64, 64), "image/png");

        using var svg = await PutAsync(admin, "logo", "<svg onload=\"alert(1)\"/>"u8.ToArray(), "image/svg+xml");
        using var large = await PutAsync(
            admin,
            "logo",
            BrandingPictures.Png(64, 64, BrandingImageCheck.MaxLogoBytes + 10),
            "image/png"
        );
        var view = await admin.GetFromJsonAsync<BrandingView>($"{V1}/branding", Json, Cancel);

        Assert.AreEqual(HttpStatusCode.BadRequest, svg.StatusCode);
        StringAssert.Contains(await svg.Content.ReadAsStringAsync(Cancel), "SVG pictures aren't accepted");
        Assert.IsTrue(
            large.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge,
            $"{large.StatusCode}"
        );
        Assert.IsNotNull(view!.Logo);
        Assert.AreEqual(
            BrandingImageFormat.Png,
            factory.Services.GetRequiredService<BrandingImages>().Find(BrandingImageKind.Logo)?.Format
        );
    }

    [TestMethod]
    public async Task OnlyServerAdministratorsChangeTheBranding()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        await TokenClients.CreateUserAsync(admin, "member", [], Cancel);
        var member = await ApiClients.SignInAsync(factory, "member", "member-password", Cancel);
        using var visitor = ApiClients.Create(factory);

        using var byMember = await PutAsync(member, "logo", BrandingPictures.Png(64, 64), "image/png");
        using var byVisitor = await PutAsync(visitor, "logo", BrandingPictures.Png(64, 64), "image/png");
        using var removedByMember = await member.DeleteAsync($"{V1}/branding/logo", Cancel);
        using var settingByMember = await SaveAsync(member, new() { ["branding.name"] = "Mine" });

        Assert.AreEqual(HttpStatusCode.Forbidden, byMember.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, byVisitor.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, removedByMember.StatusCode);
        Assert.AreNotEqual(HttpStatusCode.OK, settingByMember.StatusCode);
        Assert.IsNull(factory.Services.GetRequiredService<BrandingImages>().Find(BrandingImageKind.Logo));
    }

    private Task<HttpResponseMessage> SaveAsync(HttpClient client, Dictionary<string, JsonNode?> values) =>
        client.PatchAsJsonAsync($"{V1}/settings?level=server", new SettingChanges(values), Json, Cancel);

    private Task<HttpResponseMessage> PutAsync(HttpClient client, string kind, byte[] content, string type)
    {
        var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue(type);
        return client.PutAsync($"{V1}/branding/{kind}", body, Cancel);
    }
}
