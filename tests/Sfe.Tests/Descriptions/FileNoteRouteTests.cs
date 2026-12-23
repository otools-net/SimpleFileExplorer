using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.FileNotes;
using Otools.Net.Sfe.Api.Endpoints.FolderRights;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Notes;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Descriptions;

/// <summary>
/// The description of a file, one for the whole space (agents/docs/features/descriptions.md): the routes, its length,
/// what listings, searches, properties and details show to whom, the right, and the update that brings the tables.
/// </summary>
[TestClass]
public sealed class FileNoteRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/file-notes";
    private const string Photo = "Media/photo.jpg";
    private const string Text = "RFile1.txt";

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
    public async Task AFileIsDescribedForEveryoneAndTheDescriptionTakenAway()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");

        var written = await WriteAsync(admin, new FileNoteInput(Photo, "\r\n\r\nA day at the **beach**.\r\n\r\n"));
        var changed = await WriteAsync(alice, new FileNoteInput(Photo, "Ana's birthday"));
        var read = await GetAsync<FileNoteView>(admin, $"{Url}?path={Photo}");
        var listed = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media");
        var found = await GetAsync<SearchResults>(alice, $"{V1}/search?q=desc:birthday");
        var properties = await GetAsync<ItemProperties>(admin, $"{V1}/files/properties?path={Photo}");
        var details = await GetAsync<FileDetails>(alice, $"{V1}/files/details?path={Photo}");
        var cleared = await WriteAsync(admin, new FileNoteInput(Photo, "  \n "));
        var afterwards = await GetAsync<DirectoryListing>(alice, $"{V1}/browse?path=Media");
        var none = await GetAsync<FileNoteView>(alice, $"{Url}?path={Photo}");

        Assert.AreEqual("A day at the **beach**.", written.Text, "Blank lines around it and Windows line ends dropped");
        Assert.AreEqual(ApiClients.AdminName, written.Author);
        Assert.IsNotNull(written.UpdatedAt);
        Assert.AreEqual(TimeSpan.Zero, written.UpdatedAt.Value.Offset, "UTC");
        Assert.AreEqual("alice", changed.Author, "One description: Alice wrote it last");
        Assert.AreEqual(changed, read);
        Assert.IsTrue(listed.Items.Single(i => i.Name == "photo.jpg").Described);
        Assert.IsNull(listed.Items.Single(i => i.Name == "Episode 2.mkv").Described);
        Assert.AreEqual(Photo, found.Items.Single().Path);
        Assert.IsTrue(found.Items.Single().Described, "Search results carry the mark too");
        Assert.AreEqual("Ana's birthday", properties.Note?.Text);
        Assert.AreEqual("Ana's birthday", details.Note?.Text);
        Assert.AreEqual(new FileNoteView(Photo, null, null, null), cleared);
        Assert.IsNull(afterwards.Items.Single(i => i.Name == "photo.jpg").Described);
        Assert.IsNull(none.Text);
    }

    [TestMethod]
    public async Task OnlyFilesOfTheLibraryAndTextsUpToTheCapAreTaken()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        var longest = new string('x', FileNote.MaxTextLength);

        using var missing = await PutAsync(admin, new FileNoteInput("Nowhere.txt", "x"));
        using var folder = await PutAsync(admin, new FileNoteInput("Media", "x"));
        using var outside = await PutAsync(admin, new FileNoteInput("../outside.txt", "x"));
        using var nothing = await PutAsync(admin, new FileNoteInput(Text));
        using var tooLong = await PutAsync(admin, new FileNoteInput(Text, longest + "y"));
        var atTheCap = await WriteAsync(admin, new FileNoteInput(Text, longest));
        using var folderRead = await admin.GetAsync($"{Url}?path=Media", Token);

        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, folder.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, outside.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, nothing.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, tooLong.StatusCode);
        StringAssert.Contains(await tooLong.Content.ReadAsStringAsync(Token), "10,000");
        Assert.AreEqual(FileNote.MaxTextLength, atTheCap.Text?.Length);
        Assert.AreEqual(HttpStatusCode.NotFound, folderRead.StatusCode);
    }

    [TestMethod]
    public async Task VisitorsReadAndSearchTheDescriptionsButCantWriteThem()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        await WriteAsync(admin, new FileNoteInput(Text, "Notes of the meeting"));
        using (
            var open = await admin.PutAsJsonAsync(
                $"{V1}/access/tenant/guest-access",
                new { guestAccess = true },
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);
        }

        var visitor = ApiClients.Create(factory);
        _disposables.Add(visitor);
        using var put = await PutAsync(visitor, new FileNoteInput(Text, "Mine now"));
        var read = await GetAsync<FileNoteView>(visitor, $"{Url}?path={Text}");
        var found = await GetAsync<SearchResults>(visitor, $"{V1}/search?q=desc:meeting");

        Assert.IsFalse(RightCatalog.Find(Rights.DescribeFiles)!.GuestAllowed);
        Assert.IsTrue(
            put.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            put.StatusCode.ToString()
        );
        Assert.AreEqual("Notes of the meeting", read.Text);
        Assert.IsNull(read.Author, "The author's name is not told to visitors");
        Assert.AreEqual(Text, found.Items.Single().Path);
    }

    [TestMethod]
    public async Task FolderRulesHideDescriptionsAndAReadOnlyFolderStillTakesThem()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        await WriteAsync(admin, new FileNoteInput(Photo, "Hidden beach"));
        await WriteAsync(admin, new FileNoteInput("ChildDir/AFile1.txt", "Read-only beach"));
        await RuleAsync(admin, "Media", FolderLevel.Hidden);
        await RuleAsync(admin, "ChildDir", FolderLevel.Read);

        using var hiddenRead = await alice.GetAsync($"{Url}?path={Photo}", Token);
        using var hiddenWrite = await PutAsync(alice, new FileNoteInput(Photo, "x"));
        var readOnly = await GetAsync<FileNoteView>(alice, $"{Url}?path=ChildDir/AFile1.txt");
        var readOnlyWrite = await WriteAsync(alice, new FileNoteInput("ChildDir/AFile1.txt", "Read-only beach, seen"));
        var found = await GetAsync<SearchResults>(alice, $"{V1}/search?q=desc:beach");

        Assert.AreEqual(HttpStatusCode.NotFound, hiddenRead.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, hiddenWrite.StatusCode);
        Assert.AreEqual("Read-only beach", readOnly.Text);
        // As tags and ratings: the description is kept in the index, not on the disk, so Read is enough.
        Assert.AreEqual("alice", readOnlyWrite.Author);
        CollectionAssert.AreEqual(new[] { "ChildDir/AFile1.txt" }, found.Items.Select(i => i.Path).ToArray());
    }

    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTablesAndTheRight()
    {
        TestLibrary.RequireSqlite();
        await using (var factory = ApiClients.CreateFactory(_library))
            await ApiClients.SetUpAsync(factory, Token);
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                DROP TABLE "TrashNotes";
                DROP TABLE "MissingFileNotes";
                DROP TABLE "FileNotes";
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.DescribeFiles}';
                UPDATE "Tenants" SET "RightsRevision" = 24;
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.87.0'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var admin = await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token);
        _disposables.Add(admin);
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var written = await WriteAsync(admin, new FileNoteInput(Text, "After the update"));

        Assert.AreEqual("After the update", written.Text);
        Assert.Contains(Rights.DescribeFiles, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.Contains(Rights.DescribeFiles, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.DescribeFiles, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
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

    private async Task RuleAsync(HttpClient admin, string folder, FolderLevel level)
    {
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Id;
        var rule = new FolderRuleChange(folder, users, null, level);
        using var ruled = await admin.PutAsJsonAsync($"{V1}/access/folder-rules", rule, Json, Token);
        Assert.AreEqual(HttpStatusCode.OK, ruled.StatusCode, await ruled.Content.ReadAsStringAsync(Token));
    }

    private async Task<FileNoteView> WriteAsync(HttpClient client, FileNoteInput input)
    {
        using var response = await PutAsync(client, input);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<FileNoteView>(Json, Token))!;
    }

    private Task<HttpResponseMessage> PutAsync(HttpClient client, FileNoteInput input) =>
        client.PutAsJsonAsync(Url, input, Json, Token);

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
