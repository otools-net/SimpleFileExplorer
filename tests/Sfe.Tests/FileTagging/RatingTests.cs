using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.FileRating;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.FileTagging;

/// <summary>
/// The rating of a file, one for the whole space (agents/docs/features/favourites-and-ratings.md): the routes, what
/// listings and searches show to whom, and the right.
/// </summary>
[TestClass]
public sealed class RatingTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/file-ratings";

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AFileIsRatedForEveryoneAndTheRatingTakenAway()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");

        var rated = await RateAsync(admin, new RatingInput("Media/photo.jpg", 4));
        var changed = await RateAsync(alice, new RatingInput("Media/photo.jpg", 5));
        var adminMedia = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media");
        var aliceFound = await GetAsync<SearchResults>(alice, $"{V1}/search?q=rating:5");
        var cleared = await RateAsync(admin, new RatingInput("Media/photo.jpg", 0));
        var afterwards = await GetAsync<DirectoryListing>(alice, $"{V1}/browse?path=Media");

        Assert.AreEqual(new RatingView("Media/photo.jpg", 4), rated);
        Assert.AreEqual(new RatingView("Media/photo.jpg", 5), changed);
        Assert.AreEqual(5, adminMedia.Items.Single(i => i.Name == "photo.jpg").Rating, "One rating, Alice's last");
        Assert.AreEqual("Media/photo.jpg", aliceFound.Items.Single().Path);
        Assert.AreEqual(5, aliceFound.Items.Single().Rating, "Search results carry it too");
        Assert.AreEqual(new RatingView("Media/photo.jpg", null), cleared);
        Assert.IsNull(afterwards.Items.Single(i => i.Name == "photo.jpg").Rating);
    }

    [TestMethod]
    public async Task OnlyWholeRatingsOfFilesOfTheLibraryAreTaken()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        using var missing = await PutAsync(admin, Url, new RatingInput("Nowhere.txt", 3));
        using var folder = await PutAsync(admin, Url, new RatingInput("Media", 3));
        using var tooMany = await PutAsync(admin, Url, new RatingInput("RFile1.txt", 6));
        using var negative = await PutAsync(admin, Url, new RatingInput("RFile1.txt", -1));
        using var nothing = await PutAsync(admin, Url, new RatingInput("RFile1.txt"));
        using var unknownInBatch = await PutAsync(
            admin,
            $"{Url}/batch",
            new RatingsInput(["RFile1.txt", "Nowhere.txt"], 3)
        );
        var tooLong = Enumerable.Repeat("RFile1.txt", MarkTargets.MaxFilesPerChange + 1).ToList();
        using var overLimit = await PutAsync(admin, $"{Url}/batch", new RatingsInput(tooLong, 3));

        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, folder.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, negative.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, nothing.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknownInBatch.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, overLimit.StatusCode);
        var listed = await GetAsync<DirectoryListing>(admin, $"{V1}/browse");
        Assert.IsNull(listed.Items.Single(i => i.Name == "RFile1.txt").Rating, "A refused batch changes nothing");
    }

    [TestMethod]
    public async Task ASelectionIsRatedAtOnce()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        using var response = await PutAsync(admin, $"{Url}/batch", new RatingsInput(["RFile1.txt", "RFile2"], 2));
        var views = await response.Content.ReadFromJsonAsync<List<RatingView>>(Json, Token);
        var found = await GetAsync<SearchResults>(admin, $"{V1}/search?q=rating:2");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        CollectionAssert.AreEqual(
            new[] { new RatingView("RFile1.txt", 2), new RatingView("RFile2", 2) },
            views!.ToArray()
        );
        CollectionAssert.AreEquivalent(new[] { "RFile1.txt", "RFile2" }, found.Items.Select(i => i.Path).ToArray());
    }

    [TestMethod]
    public async Task VisitorsSeeAndSearchTheRatingsButCantRate()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        await RateAsync(admin, new RatingInput("RFile1.txt", 3));
        using (var open = await PutAsync(admin, $"{V1}/access/tenant/guest-access", new { guestAccess = true }))
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);

        var visitor = ApiClients.Create(factory);
        _disposables.Add(visitor);
        using var put = await PutAsync(visitor, Url, new RatingInput("RFile1.txt", 5));
        var listed = await GetAsync<DirectoryListing>(visitor, $"{V1}/browse");
        var found = await GetAsync<SearchResults>(visitor, $"{V1}/search?q=rating:>=3");
        var sorted = await GetAsync<SearchResults>(visitor, $"{V1}/search?q=&sort=rating");

        Assert.IsFalse(RightCatalog.Find(Rights.RateFiles)!.GuestAllowed);
        Assert.IsTrue(
            put.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            put.StatusCode.ToString()
        );
        Assert.AreEqual(3, listed.Items.Single(i => i.Name == "RFile1.txt").Rating);
        Assert.AreEqual("RFile1.txt", found.Items.Single().Path);
        Assert.AreEqual("RFile1.txt", sorted.Items[0].Path, "The rated files come first");
    }

    private WebApplicationFactory<Program> Factory()
    {
        var factory = ApiClients.CreateFactory(_library);
        _disposables.Add(factory);
        return factory;
    }

    private async Task<HttpClient> AccountAsync(WebApplicationFactory<Program> factory, HttpClient admin, string name)
    {
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users);
        var input = new UserInput(name, Password: $"{name}-password", GroupIds: [users.Id]);
        using (var created = await admin.PostAsJsonAsync($"{V1}/access/users", input, Json, Token))
            Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        var client = await ApiClients.SignInAsync(factory, name, $"{name}-password", Token);
        _disposables.Add(client);
        return client;
    }

    private async Task<RatingView> RateAsync(HttpClient client, RatingInput input)
    {
        using var response = await PutAsync(client, Url, input);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<RatingView>(Json, Token))!;
    }

    private Task<HttpResponseMessage> PutAsync<T>(HttpClient client, string url, T input) =>
        client.PutAsJsonAsync(url, input, Json, Token);

    private async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Token);
        Assert.AreEqual(
            HttpStatusCode.OK,
            response.StatusCode,
            $"{url}: {await response.Content.ReadAsStringAsync(Token)}"
        );
        return (await response.Content.ReadFromJsonAsync<T>(Json, Token))!;
    }
}
