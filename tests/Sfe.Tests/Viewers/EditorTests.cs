using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Endpoints.Viewers;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Editing;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Models;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Viewers;

/// <summary>The picture editor's saves (<see cref="EditedImages"/>), its route, right and settings.</summary>
[TestClass]
public sealed class EditorTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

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
    public async Task SavesANewFileUnderTheOriginalsFoldersInTheOutputFolder()
    {
        await using var core = await CoreServices.CreateAsync(_library);
        var editor = core.Get<EditedImages>();
        var original = await File.ReadAllBytesAsync(
            _library.FullPath("Media/photo.jpg"),
            TestContext.CancellationToken
        );

        var first = await editor.SaveAsync(
            "Media/photo.jpg",
            new MemoryStream(Png(640, 480)),
            TestContext.CancellationToken
        );
        var second = await editor.SaveAsync(
            "Media/photo.jpg",
            new MemoryStream(Png(320, 200)),
            TestContext.CancellationToken
        );
        var search = await core.Get<FileSearchService>()
            .SearchAsync(new SearchAsk { Query = "photo", Limit = 10 }, TestContext.CancellationToken);

        Assert.AreEqual(EditedImageOutcome.Saved, first.Outcome, first.Message);
        Assert.AreEqual(new EditedImage("Edited/Media/photo.png", 640, 480, Png(640, 480).Length), first.Image);
        Assert.AreEqual("Edited/Media/photo (2).png", second.Image!.Path, "An existing file is never written over");
        CollectionAssert.AreEqual(
            Png(640, 480),
            await File.ReadAllBytesAsync(_library.FullPath("Edited/Media/photo.png"), TestContext.CancellationToken)
        );
        CollectionAssert.AreEqual(
            original,
            await File.ReadAllBytesAsync(_library.FullPath("Media/photo.jpg"), TestContext.CancellationToken),
            "The original is untouched"
        );
        CollectionAssert.IsSubsetOf(
            new[] { "Edited/Media/photo (2).png", "Edited/Media/photo.png" },
            search!.Items.Select(i => i.Path).ToList(),
            "Indexed at once, before the next scan"
        );
    }

    [TestMethod]
    public async Task APictureOfTheOriginalsFormatKeepsItsExtension()
    {
        _library.AddFile("Photos/Beach.JPEG", 100);
        await using var core = await CoreServices.CreateAsync(_library);

        var result = await core.Get<EditedImages>()
            .SaveAsync("Photos/Beach.JPEG", new MemoryStream(Jpeg(800, 600)), TestContext.CancellationToken);

        Assert.AreEqual("Edited/Photos/Beach.JPEG", result.Image?.Path, result.Message);
        Assert.AreEqual((800, 600), (result.Image!.Width, result.Image.Height));
    }

    [TestMethod]
    public async Task WithoutAnOutputFolderTheEditGoesNextToTheOriginal()
    {
        await using var core = await CoreServices.CreateAsync(_library, settings =>
            settings["Sfe:Editor:OutputFolder"] = ""
        );
        var editor = core.Get<EditedImages>();

        var result = await editor.SaveAsync(
            "Media/photo.jpg",
            new MemoryStream(Jpeg(10, 10)),
            TestContext.CancellationToken
        );
        var again = await editor.SaveAsync(
            result.Image!.Path,
            new MemoryStream(Jpeg(5, 5)),
            TestContext.CancellationToken
        );

        Assert.AreEqual("Media/photo (edited).jpg", result.Image.Path);
        Assert.AreEqual("Media/photo (edited) (edited).jpg", again.Image?.Path);
    }

    [TestMethod]
    public async Task EditingAnEditedPictureSavesItBesideIt()
    {
        await using var core = await CoreServices.CreateAsync(_library, settings =>
            settings["Sfe:Editor:OutputFolder"] = "Work/Edits"
        );
        var editor = core.Get<EditedImages>();

        var first = await editor.SaveAsync(
            "Media/photo.jpg",
            new MemoryStream(Jpeg(10, 10)),
            TestContext.CancellationToken
        );
        var second = await editor.SaveAsync(
            first.Image!.Path,
            new MemoryStream(Jpeg(5, 5)),
            TestContext.CancellationToken
        );

        Assert.AreEqual("Work/Edits/Media/photo.jpg", first.Image.Path);
        Assert.AreEqual("Work/Edits/Media/photo (edited).jpg", second.Image?.Path, "Not Work/Edits/Work/Edits/...");
    }

    [TestMethod]
    public async Task RefusesWhatIsNotAPictureOfTheLibrary()
    {
        await using var core = await CoreServices.CreateAsync(_library);
        var editor = core.Get<EditedImages>();

        var outside = await editor.SaveAsync(
            "../outside.jpg",
            new MemoryStream(Png(1, 1)),
            TestContext.CancellationToken
        );
        var missing = await editor.SaveAsync(
            "Media/none.jpg",
            new MemoryStream(Png(1, 1)),
            TestContext.CancellationToken
        );
        var notAnImage = await editor.SaveAsync(
            "RFile1.txt",
            new MemoryStream(Png(1, 1)),
            TestContext.CancellationToken
        );
        var garbage = await editor.SaveAsync(
            "Media/photo.jpg",
            new MemoryStream("<script>alert(1)</script>"u8.ToArray()),
            TestContext.CancellationToken
        );
        var gif = await editor.SaveAsync(
            "Media/photo.jpg",
            new MemoryStream("GIF89a\x01\0\x01\0"u8.ToArray()),
            TestContext.CancellationToken
        );

        Assert.AreEqual(EditedImageOutcome.SourceNotFound, outside.Outcome);
        Assert.AreEqual(EditedImageOutcome.SourceNotFound, missing.Outcome);
        Assert.AreEqual(EditedImageOutcome.SourceNotFound, notAnImage.Outcome);
        Assert.AreEqual(EditedImageOutcome.InvalidImage, garbage.Outcome);
        Assert.AreEqual(EditedImageOutcome.InvalidImage, gif.Outcome, "Only what a browser's canvas writes");
        Assert.IsFalse(Directory.Exists(_library.FullPath("Edited")), "Nothing written");
    }

    [TestMethod]
    public async Task AnOutputFolderOutsideTheLibraryIsRefused()
    {
        await using var core = await CoreServices.CreateAsync(_library, settings =>
            settings["Sfe:Editor:OutputFolder"] = "../Elsewhere"
        );

        var result = await core.Get<EditedImages>()
            .SaveAsync("Media/photo.jpg", new MemoryStream(Png(1, 1)), TestContext.CancellationToken);
        var (_, errors) = await core.Get<SettingsService>()
            .SaveAsync(
                EditableSettings.From(
                    new Otools.Net.Sfe.Core.Options.SfeOptions
                    {
                        Root = _library.Root,
                        Editor = { OutputFolder = "../x" },
                    }
                ),
                TestContext.CancellationToken
            );

        Assert.AreEqual(EditedImageOutcome.CannotWrite, result.Outcome);
        Assert.IsFalse(Directory.Exists(Path.Combine(_library.BasePath, "Elsewhere")));
        Assert.IsNotNull(errors);
        Assert.Contains("editor.outputFolder", errors.Keys);
    }

    [TestMethod]
    public async Task TheRouteSavesForThoseWithTheRight()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);

        var config = await GetAsync<ClientConfig>(admin, $"{V1}/config");
        using var saved = await PostImageAsync(admin, "Media/photo.jpg", Jpeg(30, 20));
        var image = await saved.Content.ReadFromJsonAsync<EditedImage>(Json, TestContext.CancellationToken);
        using var invalid = await PostImageAsync(admin, "Media/photo.jpg", "not a picture"u8.ToArray());
        using var missing = await PostImageAsync(admin, "Media/missing.jpg", Jpeg(30, 20));

        Assert.AreEqual(new EditorConfig("Edited", 92), config.Editor);
        Assert.AreEqual(HttpStatusCode.Created, saved.StatusCode);
        Assert.AreEqual(new EditedImage("Edited/Media/photo.jpg", 30, 20, Jpeg(30, 20).Length), image);
        Assert.IsTrue(File.Exists(_library.FullPath("Edited/Media/photo.jpg")));
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [TestMethod]
    public async Task ACopyGoesNextToTheOriginalWhenAsked()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);

        var access = await GetAsync<EditedImageAccess>(admin, $"{V1}/editor/images/access?path=Media/photo.jpg");
        using var beside = await PostImageAsync(admin, "Media/photo.jpg", Jpeg(30, 20), "beside");
        var image = await beside.Content.ReadFromJsonAsync<EditedImage>(Json, TestContext.CancellationToken);
        using var output = await PostImageAsync(admin, "Media/photo.jpg", Jpeg(30, 20), "output");
        using var wrong = await PostImageAsync(admin, "Media/photo.jpg", Jpeg(30, 20), "elsewhere");

        Assert.AreEqual(new EditedImageCopyPlaces("Edited/Media", Output: true, Beside: true), access.CopyPlaces);
        Assert.AreEqual(HttpStatusCode.Created, beside.StatusCode);
        Assert.AreEqual("Media/photo (edited).jpg", image!.Path);
        Assert.AreEqual(HttpStatusCode.Created, output.StatusCode);
        Assert.IsTrue(File.Exists(_library.FullPath("Edited/Media/photo.jpg")));
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    [TestMethod]
    public async Task APictureInTheOutputFolderHasOnePlaceForItsCopy()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        Directory.CreateDirectory(_library.FullPath("Edited/Media"));
        await File.WriteAllBytesAsync(
            _library.FullPath("Edited/Media/photo.jpg"),
            Jpeg(30, 20),
            TestContext.CancellationToken
        );

        var access = await GetAsync<EditedImageAccess>(
            admin,
            $"{V1}/editor/images/access?path=Edited/Media/photo.jpg"
        );

        Assert.AreEqual(new EditedImageCopyPlaces(null, Output: true, Beside: true), access.CopyPlaces);
    }

    [TestMethod]
    public async Task GuestsAndAccountsWithoutTheRightCannotSave()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        using (
            await admin.PutAsJsonAsync(
                $"{V1}/access/tenant/guest-access",
                new GuestAccessChange(true),
                TestContext.CancellationToken
            )
        ) { }
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users);
        var guests = groups.Single(g => g.BuiltIn == BuiltInGroup.Guests);
        using (
            var create = await admin.PostAsJsonAsync(
                $"{V1}/access/users",
                new UserInput("alice", Password: "alice-password", GroupIds: [users.Id]),
                Json,
                TestContext.CancellationToken
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Created, create.StatusCode);
        }

        var alice = await ApiClients.SignInAsync(factory, "alice", "alice-password", TestContext.CancellationToken);
        _disposables.Add(alice);
        var visitor = ApiClients.Create(factory);
        _disposables.Add(visitor);

        using var guestGrant = await admin.PutAsJsonAsync(
            $"{V1}/access/groups/{guests.Id}",
            new GroupInput(guests.Name, Rights: [.. guests.Rights, Rights.EditImages]),
            Json,
            TestContext.CancellationToken
        );
        using var byVisitor = await PostImageAsync(visitor, "Media/photo.jpg", Png(2, 2));
        var visitorConfig = await GetAsync<ClientConfig>(visitor, $"{V1}/config");
        using var byUser = await PostImageAsync(alice, "Media/photo.jpg", Png(2, 2));
        using (
            var revoke = await admin.PutAsJsonAsync(
                $"{V1}/access/groups/{users.Id}",
                new GroupInput(users.Name, Rights: users.Rights.Where(r => r != Rights.EditImages).ToList()),
                Json,
                TestContext.CancellationToken
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, revoke.StatusCode);
        }

        using var afterRevoke = await PostImageAsync(alice, "Media/photo.jpg", Png(2, 2));
        var aliceConfig = await GetAsync<ClientConfig>(alice, $"{V1}/config");

        Assert.AreEqual(HttpStatusCode.BadRequest, guestGrant.StatusCode, "A guest may never edit");
        Assert.AreEqual(
            HttpStatusCode.Unauthorized,
            byVisitor.StatusCode,
            "Visitors without an account are asked to sign in"
        );
        Assert.IsNull(visitorConfig.Editor);
        Assert.AreEqual(HttpStatusCode.Created, byUser.StatusCode, "Users may edit by default");
        Assert.AreEqual(HttpStatusCode.Forbidden, afterRevoke.StatusCode);
        Assert.IsNull(aliceConfig.Editor);
        Assert.IsFalse(File.Exists(_library.FullPath("Edited/Media/photo (2).png")));
    }

    [TestMethod]
    public async Task SavingOverThePictureRefreshesItsSizeInTheIndex()
    {
        await using var core = await CoreServices.CreateAsync(_library);
        var file = _library.FullPath("Media/beach.jpg");
        await File.WriteAllBytesAsync(file, Jpeg(40, 30), TestContext.CancellationToken);
        await core.Get<Otools.Net.Sfe.Core.Indexing.DirectoryIndexer>()
            .IndexFilesAsync([file], TestContext.CancellationToken);
        var editor = core.Get<EditedImages>();
        var actor = new Otools.Net.Sfe.Core.Files.FileActor(null, "test");

        var saved = await editor.SaveOverAsync(
            "Media/beach.jpg",
            new MemoryStream(Jpeg(20, 10)),
            new Otools.Net.Sfe.Core.Files.TextFiles.OverwriteRequest("*", "s1", KeepPrevious: true, actor),
            TestContext.CancellationToken
        );
        var png = await editor.SaveOverAsync(
            "Media/beach.jpg",
            new MemoryStream(Png(20, 10)),
            new Otools.Net.Sfe.Core.Files.TextFiles.OverwriteRequest("*", "s1", KeepPrevious: true, actor),
            TestContext.CancellationToken
        );
        var search = await core.Get<FileSearchService>()
            .SearchAsync(new SearchAsk { Query = "beach", Limit = 10 }, TestContext.CancellationToken);

        Assert.AreEqual(EditedImageOutcome.Saved, saved.Outcome, saved.Message);
        Assert.IsNotNull(saved.Written!.TrashId, "The previous version is in the trash");
        Assert.AreEqual(EditedImageOutcome.OtherFormat, png.Outcome);
        var row = search!.Items.Single(i => i.Path == "Media/beach.jpg");
        Assert.AreEqual((20, 10), (row.Width, row.Height), "The index has the new size at once");
    }

    [TestMethod]
    public async Task SavesOverThePictureFromTheVersionItStartedFrom()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        var file = _library.FullPath("Media/beach.jpg");
        await File.WriteAllBytesAsync(file, Jpeg(40, 30), TestContext.CancellationToken);
        var trash = Path.Combine(
            _library.ThumbnailPath,
            Otools.Net.Sfe.Core.Files.WorkFolder.ServerFolderName,
            Otools.Net.Sfe.Core.Files.TrashBin.Trash.FolderName
        );
        int TrashedFiles() =>
            Directory.Exists(trash) ? Directory.GetFiles(trash, "*", SearchOption.AllDirectories).Length : 0;

        var opened = await GetAsync<EditedImageAccess>(admin, $"{V1}/editor/images/access?path=Media/beach.jpg");
        using var noVersion = await PutImageAsync(admin, "Media/beach.jpg", Jpeg(20, 30), null, "s1");
        using var otherFormat = await PutImageAsync(admin, "Media/beach.jpg", Png(20, 30), opened.Version, "s1");
        using var saved = await PutImageAsync(admin, "Media/beach.jpg", Jpeg(20, 30), opened.Version, "s1");
        var image = await saved.Content.ReadFromJsonAsync<SavedImage>(Json, TestContext.CancellationToken);
        var trashedOnce = TrashedFiles();
        using var stale = await PutImageAsync(admin, "Media/beach.jpg", Jpeg(10, 10), opened.Version, "s1");
        using var again = await PutImageAsync(
            admin,
            "Media/beach.jpg",
            Jpeg(10, 10),
            saved.Headers.ETag!.Tag.Trim('"'),
            "s1"
        );

        Assert.IsTrue(opened.Overwrite);
        Assert.IsFalse(opened.Permanent);
        Assert.AreEqual(HttpStatusCode.PreconditionRequired, noVersion.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, otherFormat.StatusCode, "A JPEG file takes a JPEG picture only");
        Assert.AreEqual(
            HttpStatusCode.OK,
            saved.StatusCode,
            await saved.Content.ReadAsStringAsync(TestContext.CancellationToken)
        );
        Assert.AreEqual(
            ("Media/beach.jpg", 20, 30, (long)Jpeg(20, 30).Length),
            (image!.Path, image.Width, image.Height, image.Size)
        );
        Assert.AreEqual($"\"{image.Version}\"", saved.Headers.ETag?.ToString());
        Assert.IsNotNull(image.TrashId);
        Assert.AreEqual(1, trashedOnce, "The previous version is in the trash");
        Assert.AreEqual(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        StringAssert.Contains(
            await stale.Content.ReadAsStringAsync(TestContext.CancellationToken),
            TextEndpoints.ChangedType
        );
        Assert.AreEqual(HttpStatusCode.OK, again.StatusCode);
        Assert.AreEqual(1, TrashedFiles(), "Once per editing session");
        CollectionAssert.AreEqual(Jpeg(10, 10), await File.ReadAllBytesAsync(file, TestContext.CancellationToken));
        // What was sent went through a file of the work folder, never memory whole (plan 6.2), and is gone with it.
        var spool = Path.Combine(
            _library.ThumbnailPath,
            Otools.Net.Sfe.Core.Files.WorkFolder.ServerFolderName,
            Otools.Net.Sfe.Core.Editing.EditedImages.SpoolFolder
        );
        Assert.IsTrue(Directory.Exists(spool), "The editor's spool folder was used");
        Assert.IsEmpty(Directory.GetFiles(spool), "No spooled upload left behind, refused ones included");
    }

    [TestMethod]
    public async Task OnlyThoseWhoMayReplaceThePictureSaveOverIt()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        var users = await GroupAsync(admin, BuiltInGroup.Users);
        using (
            var create = await admin.PostAsJsonAsync(
                $"{V1}/access/users",
                new UserInput("alice", Password: "alice-password", GroupIds: [users.Id]),
                Json,
                TestContext.CancellationToken
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Created, create.StatusCode);
        }

        var alice = await ApiClients.SignInAsync(factory, "alice", "alice-password", TestContext.CancellationToken);
        _disposables.Add(alice);
        await File.WriteAllBytesAsync(
            _library.FullPath("Media/beach.jpg"),
            Jpeg(40, 30),
            TestContext.CancellationToken
        );
        await File.WriteAllBytesAsync(
            _library.FullPath("Media/moving.gif"),
            "GIF89a"u8.ToArray(),
            TestContext.CancellationToken
        );

        var byAlice = await GetAsync<EditedImageAccess>(alice, $"{V1}/editor/images/access?path=Media/beach.jpg");
        using var aliceSaves = await PutImageAsync(alice, "Media/beach.jpg", Jpeg(20, 30), "*", "s1");
        var gif = await GetAsync<EditedImageAccess>(admin, $"{V1}/editor/images/access?path=Media/moving.gif");
        using var hidden = await admin.GetAsync(
            $"{V1}/editor/images/access?path=.sfe/trash",
            TestContext.CancellationToken
        );

        Assert.IsFalse(byAlice.Overwrite, "Users may not delete files by default: copies only");
        Assert.AreEqual(HttpStatusCode.Forbidden, aliceSaves.StatusCode);
        CollectionAssert.AreEqual(
            Jpeg(40, 30),
            await File.ReadAllBytesAsync(_library.FullPath("Media/beach.jpg"), TestContext.CancellationToken)
        );
        Assert.IsFalse(gif.Overwrite, "The editor writes JPEG, PNG and WebP only");
        Assert.AreEqual(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [TestMethod]
    public async Task SavingOverAMissingOrReadOnlyPictureOrWithoutASessionIsRefused()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        var file = _library.FullPath("Media/beach.jpg");
        await File.WriteAllBytesAsync(file, Jpeg(40, 30), TestContext.CancellationToken);

        using var missing = await PutImageAsync(admin, "Media/nothing.jpg", Jpeg(20, 30), "*", "s1");
        using var noSession = await PutImageAsync(admin, "Media/beach.jpg", Jpeg(20, 30), "*", "../s1");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        HttpResponseMessage readOnly;
        try
        {
            readOnly = await PutImageAsync(admin, "Media/beach.jpg", Jpeg(20, 30), "*", "s1");
        }
        finally
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
        using var problem = readOnly;

        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, noSession.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, readOnly.StatusCode);
        Assert.AreEqual(
            TextEndpoints.ReadOnlyType,
            (await readOnly.Content.ReadFromJsonAsync<JsonElement>(TestContext.CancellationToken))
                .GetProperty("type")
                .GetString()
        );
        CollectionAssert.AreEqual(Jpeg(40, 30), await File.ReadAllBytesAsync(file, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task TheOutputFolderIsASettingOfEachLibrary()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        var view = await GetAsync<SettingsView>(admin, $"{V1}/settings?level=tenant");
        view.Values.Editor.OutputFolder = @"Photos\Edited/";
        view.Values.Editor.Quality = 80;

        using var save = await admin.PutAsJsonAsync(
            $"{V1}/settings?level=tenant",
            view.Values,
            Json,
            TestContext.CancellationToken
        );
        var config = await GetAsync<ClientConfig>(admin, $"{V1}/config");
        var server = await GetAsync<SettingsView>(admin, $"{V1}/settings?level=server");
        using var saved = await PostImageAsync(admin, "Media/photo.jpg", Png(4, 4));
        view.Values.Editor.OutputFolder = "../outside";
        using var invalid = await admin.PutAsJsonAsync(
            $"{V1}/settings?level=tenant",
            view.Values,
            Json,
            TestContext.CancellationToken
        );

        Assert.AreEqual(
            HttpStatusCode.OK,
            save.StatusCode,
            await save.Content.ReadAsStringAsync(TestContext.CancellationToken)
        );
        Assert.AreEqual(
            new EditorConfig(OperatingSystem.IsWindows() ? "Photos/Edited" : @"Photos\Edited", 80),
            config.Editor
        );
        Assert.IsFalse(server.Keys!["editor.outputFolder"].Editable, "Paths of a library have no server-wide value");
        Assert.AreEqual(Rights.EditorSettings, SettingCatalog.Find("editor.quality")!.Right);
        Assert.AreEqual(HttpStatusCode.Created, saved.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        StringAssert.Contains(
            await invalid.Content.ReadAsStringAsync(TestContext.CancellationToken),
            "editor.outputFolder"
        );
    }

    [TestMethod]
    public async Task AnUpgradeGrantsTheNewRightsOnce()
    {
        TestLibrary.RequireSqlite();
        // A space created by 1.34: no revision, its groups without the rights added since.
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        var added = RightCatalog.All.Where(r => r.Since > 0).Select(r => r.Id).ToList();
        await using (
            var db = await factory
                .Services.GetRequiredService<IDbContextFactory<AccessDbContext>>()
                .CreateDbContextAsync(TestContext.CancellationToken)
        )
        {
            await db.GroupRights.Where(r => added.Contains(r.Right)).ExecuteDeleteAsync(TestContext.CancellationToken);
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE Tenants DROP COLUMN RightsRevision",
                TestContext.CancellationToken
            );
        }

        var upgraded = await RestartAsync();
        var users = await GroupAsync(upgraded, BuiltInGroup.Users);
        var administrators = await GroupAsync(upgraded, BuiltInGroup.Administrators);
        var guests = await GroupAsync(upgraded, BuiltInGroup.Guests);
        using (
            var revoke = await upgraded.PutAsJsonAsync(
                $"{V1}/access/groups/{users.Id}",
                new GroupInput(users.Name, Rights: users.Rights.Where(r => r != Rights.EditImages).ToList()),
                Json,
                TestContext.CancellationToken
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, revoke.StatusCode);
        }

        var restarted = await RestartAsync();

        CollectionAssert.Contains(users.Rights.ToList(), Rights.EditImages);
        CollectionAssert.DoesNotContain(users.Rights.ToList(), Rights.EditorSettings);
        CollectionAssert.IsSubsetOf(
            RightCatalog
                .All.Where(r => r.Since > 0 && r.DefaultGroups.Contains(BuiltInGroup.Administrators))
                .Select(r => r.Id)
                .ToList(),
            administrators.Rights.ToList()
        );
        // File management's rights go to the Administrators group only (revision 28): other groups get them by hand.
        CollectionAssert.Contains(administrators.Rights.ToList(), Rights.UploadFiles);
        foreach (var group in new[] { users, guests })
        {
            CollectionAssert.DoesNotContain(group.Rights.ToList(), Rights.CreateFolders);
            CollectionAssert.DoesNotContain(group.Rights.ToList(), Rights.RenameFiles);
            CollectionAssert.DoesNotContain(group.Rights.ToList(), Rights.DeleteFiles);
            CollectionAssert.DoesNotContain(group.Rights.ToList(), Rights.DeletePermanently);
            CollectionAssert.DoesNotContain(group.Rights.ToList(), Rights.MoveFiles);
            CollectionAssert.DoesNotContain(group.Rights.ToList(), Rights.CopyFiles);
            CollectionAssert.DoesNotContain(group.Rights.ToList(), Rights.UploadFiles);
        }
        CollectionAssert.DoesNotContain(guests.Rights.ToList(), Rights.EditImages);
        CollectionAssert.Contains(users.Rights.ToList(), Rights.Stream, "Added in revision 2");
        CollectionAssert.DoesNotContain(guests.Rights.ToList(), Rights.Stream);
        CollectionAssert.DoesNotContain(
            (await GroupAsync(restarted, BuiltInGroup.Users)).Rights.ToList(),
            Rights.EditImages,
            "A right taken away after the upgrade stays away"
        );
    }

    private async Task<HttpClient> RestartAsync() =>
        await ApiClients.SignInAsync(
            Factory(),
            ApiClients.AdminName,
            ApiClients.AdminPassword,
            TestContext.CancellationToken
        );

    private WebApplicationFactory<Program> Factory()
    {
        var factory = ApiClients.CreateFactory(_library);
        _disposables.Add(factory);
        return factory;
    }

    private Task<HttpResponseMessage> PostImageAsync(
        HttpClient client,
        string path,
        byte[] content,
        string? place = null
    )
    {
        var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var where = place is null ? "" : $"&place={place}";
        return client.PostAsync(
            $"{V1}/editor/images?path={Uri.EscapeDataString(path)}{where}",
            body,
            TestContext.CancellationToken
        );
    }

    private Task<HttpResponseMessage> PutImageAsync(
        HttpClient client,
        string path,
        byte[] content,
        string? version,
        string session
    )
    {
        var request = new HttpRequestMessage(
            HttpMethod.Put,
            $"{V1}/editor/images?path={Uri.EscapeDataString(path)}&session={session}"
        )
        {
            Content = new ByteArrayContent(content),
        };
        if (version is not null)
            request.Headers.TryAddWithoutValidation("If-Match", version == "*" ? "*" : $"\"{version}\"");
        return client.SendAsync(request, TestContext.CancellationToken);
    }

    private async Task<GroupInfo> GroupAsync(HttpClient admin, BuiltInGroup builtIn) =>
        (await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups")).Single(g => g.BuiltIn == builtIn);

    private async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, TestContext.CancellationToken);
        Assert.AreEqual(
            HttpStatusCode.OK,
            response.StatusCode,
            $"{url}: {await response.Content.ReadAsStringAsync(TestContext.CancellationToken)}"
        );
        return (await response.Content.ReadFromJsonAsync<T>(Json, TestContext.CancellationToken))!;
    }

    /// <summary>The start of a PNG: its signature and header chunk, which is what the server reads.</summary>
    private static byte[] Png(int width, int height)
    {
        var bytes = new byte[33];
        new byte[]
        {
            0x89,
            0x50,
            0x4E,
            0x47,
            0x0D,
            0x0A,
            0x1A,
            0x0A,
            0,
            0,
            0,
            13,
            (byte)'I',
            (byte)'H',
            (byte)'D',
            (byte)'R',
        }.CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), height);
        bytes[24] = 8;
        bytes[25] = 6;
        return bytes;
    }

    /// <summary>The start of a JPEG: its start marker and frame header.</summary>
    private static byte[] Jpeg(int width, int height)
    {
        var bytes = new byte[]
        {
            0xFF,
            0xD8,
            0xFF,
            0xC0,
            0,
            17,
            8,
            0,
            0,
            0,
            0,
            3,
            1,
            0x22,
            0,
            2,
            0x11,
            1,
            3,
            0x11,
            1,
            0xFF,
            0xD9,
        };
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(7), (ushort)height);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(9), (ushort)width);
        return bytes;
    }
}
