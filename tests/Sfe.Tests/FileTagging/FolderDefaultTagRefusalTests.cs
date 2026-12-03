using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.FileTagging;

/// <summary>
/// <c>PUT api/folder-default-tags</c> refused: which field the problem names and what it says, from the request
/// itself, from the change of the files and from the change of the default tags.
/// </summary>
[TestClass]
public sealed class FolderDefaultTagRefusalTests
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
        _factory = ApiClients.CreateFactory(_library);
        _admin = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _admin?.Dispose();
        _factory?.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task EachRefusalNamesItsField()
    {
        await RefusedAsync(new FolderDefaultTagsChange("Media"), "add", "No tag to add or remove.");
        await RefusedAsync(new FolderDefaultTagsChange("Media", Add: [9999]), "add", "Tag 9999 does not exist.");
        await RefusedAsync(new FolderDefaultTagsChange("Media", Remove: [9998]), "remove", "Tag 9998 does not exist.");
        // Through the files' change first: the scope tagger refuses it before the folder's tags change.
        await RefusedAsync(
            new FolderDefaultTagsChange("Media", Remove: [9997], RemoveFromFiles: true),
            "remove",
            "Tag 9997 does not exist."
        );
        await RefusedAsync(
            new FolderDefaultTagsChange("Media", Add: [9996], AddToFiles: true),
            "add",
            "Tag 9996 does not exist."
        );
    }

    [TestMethod]
    public async Task AFolderThatIsNotThereIsNotFound()
    {
        using var missing = await _admin.PutAsJsonAsync(
            $"{V1}/folder-default-tags",
            new FolderDefaultTagsChange("Nope", Add: [BuiltInTags.Favorite], AddToFiles: true),
            Token
        );

        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private async Task RefusedAsync(FolderDefaultTagsChange change, string field, string message)
    {
        using var response = await _admin.PutAsJsonAsync($"{V1}/folder-default-tags", change, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Token))!;
        CollectionAssert.AreEqual(new[] { field }, problem.Errors.Keys.ToArray());
        CollectionAssert.AreEqual(new[] { message }, problem.Errors[field]);
    }
}
