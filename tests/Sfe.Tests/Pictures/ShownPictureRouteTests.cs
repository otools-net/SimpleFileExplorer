using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Core.Pictures.Raw;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures;

/// <summary>
/// <c>GET api/v1/pictures/{path}</c>: the JPEG shown for a HEIC or RAW file, nothing for other files.
/// </summary>
[TestClass]
public sealed class ShownPictureRouteTests
{
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        TestSamples.CopyFormatTo("preview.dng", _library.FullPath("Photos/raw.DNG"));
        _factory = ApiClients.CreateFactory(_library);
        _admin = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        _admin.Dispose();
        await _factory.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task ARawFilesPictureIsAJpegNotKeptByTheBrowser()
    {
        using var response = await _admin.GetAsync($"{V1}/pictures/Photos/raw.DNG", Token);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("image/jpeg", response.Content.Headers.ContentType?.MediaType);
        Assert.IsTrue(response.Headers.CacheControl?.NoStore);
        Assert.AreEqual(6, JpegOrientation.Read(await response.Content.ReadAsByteArrayAsync(Token)));
    }

    [TestMethod]
    public async Task OtherFilesHaveNoPicture()
    {
        TestSamples.CopyTo("testsrc-160x120.jpg", _library.FullPath("Photos/plain.jpg"));

        using var response = await _admin.GetAsync($"{V1}/pictures/Photos/plain.jpg", Token);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task NoPictureWithoutSigningIn()
    {
        using var anonymous = _factory.CreateClient();

        using var response = await anonymous.GetAsync($"{V1}/pictures/Photos/raw.DNG", Token);

        Assert.AreNotEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
