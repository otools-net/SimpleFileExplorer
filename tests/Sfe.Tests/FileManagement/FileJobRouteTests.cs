using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.FileManagement;

/// <summary>
/// Moves and copies through HTTP. Alice is in Users, which may move and copy, with SpecialDir hidden and Media
/// read-only; Carol may only browse. Visitors don't see RepeatedDir.
/// </summary>
[TestClass]
public sealed class FileJobRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private HttpClient _alice = null!;
    private HttpClient _carol = null!;
    private FolderRuleService _rules = null!;
    private int _tenant;
    private int _users;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        _admin = await ApiClients.SetUpAsync(_factory, Token);
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        _tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var users = (await accounts.GetBuiltInGroupAsync(_tenant, BuiltInGroup.Users, Token))!;
        _users = users.Id;
        Assert.AreEqual(
            AccessStatus.Ok,
            (
                await accounts.UpdateGroupAsync(
                    _tenant,
                    _users,
                    new GroupInput(
                        users.Name,
                        Rights: [.. users.Rights, Rights.MoveFiles, Rights.CopyFiles],
                        MemberIds: users.MemberIds
                    ),
                    cancellationToken: Token
                )
            ).Status
        );
        var readers = (
            await accounts.CreateGroupAsync(
                _tenant,
                new GroupInput("Readers", Rights: [Rights.Browse]),
                cancellationToken: Token
            )
        ).Value!;
        await accounts.CreateUserAsync(
            new UserInput("alice", Password: "alice-password-1", GroupIds: [_users]),
            null,
            Token
        );
        await accounts.CreateUserAsync(
            new UserInput("carol", Password: "carol-password-1", GroupIds: [readers.Id]),
            null,
            Token
        );
        _rules = _factory.Services.GetRequiredService<FolderRuleService>();
        await RuleAsync(FolderPrincipalRef.Group(_users), "SpecialDir", FolderLevel.Hidden);
        await RuleAsync(FolderPrincipalRef.Group(_users), "Media", FolderLevel.Read);
        var guests = (await accounts.GetBuiltInGroupAsync(_tenant, BuiltInGroup.Guests, Token))!;
        await RuleAsync(FolderPrincipalRef.Group(guests.Id), "RepeatedDir", FolderLevel.Hidden);
        _alice = await ApiClients.SignInAsync(_factory, "alice", "alice-password-1", Token);
        _carol = await ApiClients.SignInAsync(_factory, "carol", "carol-password-1", Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _carol?.Dispose();
        _alice?.Dispose();
        _admin?.Dispose();
        _factory?.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AMoveRunsInTheBackgroundAndReportsEachItem()
    {
        var started = await StartAsync(
            _alice,
            new FileJobRequest(
                FileJobKind.Move,
                ["ChildDir/AFile1.txt", "Media/photo.jpg", "SpecialDir/SDEspañol"],
                "RepeatedDir"
            )
        );
        var job = await FinishedAsync(_alice, started.Id);

        Assert.AreEqual(FileJobState.Completed, job.State);
        var byPath = job.Results.ToDictionary(r => r.Path);
        Assert.AreEqual(
            FileOperationStatus.Done,
            byPath["ChildDir/AFile1.txt"].Status,
            byPath["ChildDir/AFile1.txt"].Message
        );
        Assert.AreEqual(FileOperationStatus.Forbidden, byPath["Media/photo.jpg"].Status, "Read-only folder");
        Assert.AreEqual(FileOperationStatus.NotFound, byPath["SpecialDir/SDEspañol"].Status, "Hidden folder");
        Assert.IsTrue(File.Exists(_library.FullPath("RepeatedDir/AFile1.txt")));
        Assert.IsTrue(File.Exists(_library.FullPath("Media/photo.jpg")));

        var list = await _alice.GetFromJsonAsync<FileJobView[]>($"{V1}/files/jobs", Json, Token);
        Assert.AreEqual(started.Id, list!.Single().Id);
    }

    [TestMethod]
    public async Task ACopyFromAReadOnlyFolderIsAllowed()
    {
        var job = await FinishedAsync(
            _alice,
            (await StartAsync(_alice, new FileJobRequest(FileJobKind.Copy, ["Media/photo.jpg"], "ChildDir"))).Id
        );

        Assert.AreEqual(FileOperationStatus.Done, job.Results.Single().Status, job.Results.Single().Message);
        Assert.IsTrue(File.Exists(_library.FullPath("ChildDir/photo.jpg")));
        Assert.IsTrue(File.Exists(_library.FullPath("Media/photo.jpg")));
    }

    [TestMethod]
    public async Task ANameClashIsAskedAndAnsweredByItsOwnerOnly()
    {
        _library.AddFile("ChildDir/RFile1.txt", 5);
        var started = await StartAsync(_alice, new FileJobRequest(FileJobKind.Copy, ["RFile1.txt"], "ChildDir"));
        var waiting = await WaitForAsync(_alice, started.Id, j => j.State == FileJobState.Waiting);
        Assert.AreEqual("RFile1.txt", waiting.Conflict!.Existing.Name);

        using (
            var other = await _admin.PostAsJsonAsync(
                $"{V1}/files/jobs/{started.Id}/answer",
                new JobAnswer(ConflictChoice.Skip),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.NotFound, other.StatusCode, "Someone else's job");
        }

        using (var other = await _admin.GetAsync($"{V1}/files/jobs/{started.Id}", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, other.StatusCode);
        using (
            var answered = await _alice.PostAsJsonAsync(
                $"{V1}/files/jobs/{started.Id}/answer",
                new JobAnswer(ConflictChoice.KeepBoth),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.NoContent, answered.StatusCode);
        }

        var job = await FinishedAsync(_alice, started.Id);
        Assert.AreEqual("ChildDir/RFile1 (2).txt", job.Results.Single().NewPath);
        using (
            var again = await _alice.PostAsJsonAsync(
                $"{V1}/files/jobs/{started.Id}/answer",
                new JobAnswer(ConflictChoice.Skip),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Conflict, again.StatusCode, "Nothing asked");
        }
    }

    [TestMethod]
    public async Task TwoFoldersAreMergedWhenAnsweredSoAndFilesNever()
    {
        _library.AddFile("ChildDir/RepeatedDir/RDFile1.txt", 5);
        var started = await StartAsync(_alice, new FileJobRequest(FileJobKind.Copy, ["RepeatedDir"], "ChildDir"));
        var folders = await WaitForAsync(_alice, started.Id, j => j.Conflict?.Source.Name == "RepeatedDir");
        Assert.IsTrue(folders.Conflict!.CanMerge);
        Assert.AreEqual(HttpStatusCode.NoContent, await AnswerAsync(started.Id, ConflictChoice.Merge));
        await WaitForAsync(_alice, started.Id, j => j.Conflict?.Source.Name == "RDFile1.txt");
        Assert.AreEqual(HttpStatusCode.Conflict, await AnswerAsync(started.Id, ConflictChoice.Merge), "A file");
        Assert.AreEqual(HttpStatusCode.NoContent, await AnswerAsync(started.Id, ConflictChoice.Skip));

        var result = (await FinishedAsync(_alice, started.Id)).Results.Single();
        Assert.IsTrue(result.Merged);
        Assert.AreEqual("ChildDir/RepeatedDir", result.NewPath);
        Assert.AreEqual(5, new FileInfo(_library.FullPath("ChildDir/RepeatedDir/RDFile1.txt")).Length);
        Assert.IsTrue(File.Exists(_library.FullPath("ChildDir/RepeatedDir/RDFile2.txt")));
    }

    private async Task<HttpStatusCode> AnswerAsync(int id, ConflictChoice choice)
    {
        using var answered = await _alice.PostAsJsonAsync(
            $"{V1}/files/jobs/{id}/answer",
            new JobAnswer(choice),
            Json,
            Token
        );
        return answered.StatusCode;
    }

    [TestMethod]
    public async Task AWaitingJobCanBeCancelled()
    {
        _library.AddFile("ChildDir/RFile1.txt", 5);
        var started = await StartAsync(
            _alice,
            new FileJobRequest(FileJobKind.Move, ["RFile1.txt", "RFile2"], "ChildDir")
        );
        await WaitForAsync(_alice, started.Id, j => j.State == FileJobState.Waiting);

        using (var cancelled = await _alice.PostAsync($"{V1}/files/jobs/{started.Id}/cancel", null, Token))
            Assert.AreEqual(HttpStatusCode.NoContent, cancelled.StatusCode);

        var job = await FinishedAsync(_alice, started.Id);
        Assert.AreEqual(FileJobState.Cancelled, job.State);
        Assert.IsTrue(File.Exists(_library.FullPath("RFile2")));
    }

    [TestMethod]
    [DataRow(Rights.MoveFiles)]
    [DataRow(Rights.CopyFiles)]
    [DataRow(Rights.ExtractFiles)]
    [DataRow(Rights.CompressFiles)]
    public void AJobsRightIsNeverAGuests(string right)
    {
        // A job of no account would be every guest's (audit B13): guests must never start one.
        Assert.IsFalse(RightCatalog.Find(right)!.GuestAllowed, right);
    }

    [TestMethod]
    public async Task MovingAndCopyingNeedTheirRights()
    {
        using (
            var refused = await _carol.PostAsJsonAsync(
                $"{V1}/files/jobs",
                new FileJobRequest(FileJobKind.Copy, ["RFile1.txt"], "ChildDir"),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        }

        using (var listed = await _carol.GetAsync($"{V1}/files/jobs", Token))
            Assert.AreEqual(HttpStatusCode.Forbidden, listed.StatusCode);
        using (
            var empty = await _alice.PostAsJsonAsync(
                $"{V1}/files/jobs",
                new FileJobRequest(FileJobKind.Copy, [], "ChildDir"),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, empty.StatusCode);
        }
    }

    [TestMethod]
    public async Task TheCheckTellsWhoWouldGainAccess()
    {
        using var response = await _alice.PostAsJsonAsync(
            $"{V1}/files/jobs/check",
            new MoveCheckRequest(["RepeatedDir/ChildDir", "RFile1.txt", "SpecialDir"], ""),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        var check = (await response.Content.ReadFromJsonAsync<MoveCheck>(Json, Token))!;

        var gain = check.Gains.Single();
        Assert.AreEqual("RepeatedDir/ChildDir", gain.Folder);
        Assert.AreEqual("Visitors", gain.Who);
        Assert.IsTrue(gain.IsGroup);
        Assert.AreEqual(FolderLevel.Hidden, gain.Before);
    }

    [TestMethod]
    public async Task KeepingAccessPinsWhatTheFolderHad()
    {
        var job = await FinishedAsync(
            _alice,
            (
                await StartAsync(
                    _alice,
                    new FileJobRequest(
                        FileJobKind.Move,
                        ["RepeatedDir/ChildDir"],
                        "",
                        ConflictChoice.KeepBoth,
                        KeepAccess: true
                    )
                )
            ).Id
        );

        Assert.AreEqual(FileOperationStatus.Done, job.Results.Single().Status, job.Results.Single().Message);
        Assert.AreEqual("ChildDir (2)", job.Results.Single().NewPath);
        var rules = await _rules.GetAsync(_tenant, Token);
        Assert.IsTrue(
            rules.Any(r => r.Path == "ChildDir (2)" && r.Level == FolderLevel.Hidden),
            string.Join(", ", rules.Select(r => $"{r.Path}={r.Level}"))
        );
    }

    [TestMethod]
    public async Task ACompressionLeavesOutWhatThePersonDoesNotSeeAndNeverShowsItsPassword()
    {
        using (
            var refused = await _alice.PostAsJsonAsync(
                $"{V1}/files/jobs/compress",
                new CompressRequest(["Media"], "ChildDir"),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode, "Users may not compress yet");
        }

        using (
            var wrongRoute = await _admin.PostAsJsonAsync(
                $"{V1}/files/jobs",
                new FileJobRequest(FileJobKind.Compress, ["Media"], "ChildDir"),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, wrongRoute.StatusCode);
        }

        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var users = (await accounts.GetBuiltInGroupAsync(_tenant, BuiltInGroup.Users, Token))!;
        Assert.AreEqual(
            AccessStatus.Ok,
            (
                await accounts.UpdateGroupAsync(
                    _tenant,
                    _users,
                    new GroupInput(
                        users.Name,
                        Rights: [.. users.Rights, Rights.CompressFiles],
                        MemberIds: users.MemberIds
                    ),
                    cancellationToken: Token
                )
            ).Status
        );
        using (
            var level = await _alice.PostAsJsonAsync(
                $"{V1}/files/jobs/compress",
                new CompressRequest(["Media"], "ChildDir", Level: 10),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, level.StatusCode);
        }

        // The whole library, from a read-only folder too, into a folder Alice may change: SpecialDir isn't hers to see.
        using var started = await _alice.PostAsJsonAsync(
            $"{V1}/files/jobs/compress",
            new CompressRequest([""], "ChildDir", "everything", Password: "route-secret"),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.Accepted, started.StatusCode, await started.Content.ReadAsStringAsync(Token));
        var job = await FinishedAsync(_alice, (await started.Content.ReadFromJsonAsync<FileJobView>(Json, Token))!.Id);

        Assert.AreEqual(FileOperationStatus.Done, job.Results.Single().Status, job.Results.Single().Message);
        Assert.AreEqual("ChildDir/everything.zip", job.Results.Single().NewPath);
        var names = Sfe
            .Core.Files.Compression.Reading.ArchiveReader.ReadEntries(
                _library.FullPath("ChildDir/everything.zip"),
                Otools.Net.Sfe.Core.Files.Compression.ArchiveFormat.Zip
            )
            .Select(e => e.Name)
            .ToList();
        Assert.Contains(n => n.Contains("/Media/photo.jpg"), names);
        Assert.DoesNotContain(n => n.Contains("SpecialDir"), names);
        Assert.DoesNotContain(n => n.Contains("everything"), names);
        using var listed = await _alice.GetAsync($"{V1}/files/jobs", Token);
        Assert.DoesNotContain("route-secret", await listed.Content.ReadAsStringAsync(Token));
    }

    private async Task<FileJobView> StartAsync(HttpClient client, FileJobRequest request)
    {
        using var response = await client.PostAsJsonAsync($"{V1}/files/jobs", request, Json, Token);
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<FileJobView>(Json, Token))!;
    }

    private Task<FileJobView> FinishedAsync(HttpClient client, int id) =>
        WaitForAsync(client, id, j => j.State is FileJobState.Completed or FileJobState.Cancelled);

    private async Task<FileJobView> WaitForAsync(HttpClient client, int id, Func<FileJobView, bool> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var job = (await client.GetFromJsonAsync<FileJobView>($"{V1}/files/jobs/{id}", Json, Token))!;
            if (condition(job))
                return job;
            if (DateTime.UtcNow > until)
                throw new TimeoutException($"Job {id} is {job.State}");
            await Task.Delay(20, Token);
        }
    }

    private async Task RuleAsync(FolderPrincipalRef principal, string path, FolderLevel level) =>
        Assert.AreEqual(
            AccessStatus.Ok,
            (await _rules.SetAsync(_tenant, new FolderRuleUpdate(path, principal, level), null, Token)).Status
        );
}
