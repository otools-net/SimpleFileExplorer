using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Endpoints.Viewers;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Files.TextFiles;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Accounts.Quotas;

/// <summary>
/// The storage limits (F5.2, agents/docs/features/quotas.md): checked when an upload starts and at each chunk, with
/// the unfinished uploads counted, on copies and moves into the home folder; the space's default and an account's
/// own limit; the home folder kept while a limit holds.
/// </summary>
[TestClass]
public sealed class QuotaLimitTests : QuotaTestBase
{
    private const int Megabyte = 1024 * 1024;

    [TestMethod]
    public async Task AnUploadThatDoesNotFitIsRefusedAtTheStartWithTheRoomLeft()
    {
        await LimitAliceAsync(1);
        await UploadAsync(Alice, "Homes/alice", "first.bin", Megabyte / 4);
        await UsedAsync(Megabyte / 4);

        using var refused = await StartAsync(Alice, "Homes/alice", "big.bin", Megabyte);
        var problem = await refused.Content.ReadAsStringAsync(Token);

        Assert.AreEqual((HttpStatusCode)507, refused.StatusCode, problem);
        StringAssert.Contains(problem, "big.bin");
        StringAssert.Contains(problem, "Homes/alice");
        StringAssert.Contains(problem, "768 KB is left");
        using var elsewhere = await StartAsync(Alice, "ChildDir", "big.bin", Megabyte);
        Assert.AreEqual(HttpStatusCode.Created, elsewhere.StatusCode, "Outside the home folder, no limit");
    }

    [TestMethod]
    public async Task UnfinishedUploadsKeepTheirRoom()
    {
        await LimitAliceAsync(1);

        using var first = await StartAsync(Alice, "Homes/alice", "a.bin", Megabyte * 6 / 10);
        using var second = await StartAsync(Alice, "Homes/alice", "Trip/b.bin", Megabyte * 6 / 10);
        var parallel = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(i => StartAsync(Admin, "Homes/alice", $"c{i}.bin", Megabyte / 4))
        );

        Assert.AreEqual(HttpStatusCode.Created, first.StatusCode);
        Assert.AreEqual((HttpStatusCode)507, second.StatusCode, "The first one's room is taken");
        Assert.AreEqual(1, parallel.Count(r => r.StatusCode == HttpStatusCode.Created), "Only one more fits");
        foreach (var response in parallel)
            response.Dispose();
    }

    [TestMethod]
    public async Task AChunkIsRefusedWhenTheLimitWasLowered()
    {
        await LimitAliceAsync(2);
        await UploadAsync(Alice, "Homes/alice", "kept.bin", Megabyte * 6 / 10);
        using var started = await StartAsync(Alice, "Homes/alice", "late.bin", Megabyte * 8 / 10);
        var upload = (await started.Content.ReadFromJsonAsync<UploadInfo>(Json, Token))!;
        using (var taken = await ChunkAsync(Alice, upload.Id, 0, new byte[1000]))
            Assert.AreEqual(HttpStatusCode.OK, taken.StatusCode);

        await LimitAliceAsync(1);
        using var refused = await ChunkAsync(Alice, upload.Id, 1000, new byte[1000]);

        Assert.AreEqual((HttpStatusCode)507, refused.StatusCode, await refused.Content.ReadAsStringAsync(Token));
        StringAssert.Contains(await refused.Content.ReadAsStringAsync(Token), "late.bin");
    }

    [TestMethod]
    public async Task CopiesAndMovesIntoTheHomeFolderMustFit()
    {
        await LimitAliceAsync(1);
        await UploadAsync(Admin, "", "large.bin", Megabyte * 2);
        await UploadAsync(Admin, "", "small.bin", Megabyte / 2);

        var copy = await JobAsync(Admin, new FileJobRequest(FileJobKind.Copy, ["large.bin"], "Homes/alice"));
        var move = await JobAsync(Admin, new FileJobRequest(FileJobKind.Move, ["large.bin"], "Homes/alice"));
        var fits = await JobAsync(Admin, new FileJobRequest(FileJobKind.Move, ["small.bin"], "Homes/alice"));

        Assert.AreEqual(FileOperationStatus.Failed, copy.Results.Single().Status);
        StringAssert.Contains(copy.Results.Single().Message, "storage limit");
        Assert.AreEqual(FileOperationStatus.Failed, move.Results.Single().Status);
        Assert.IsTrue(File.Exists(Library.FullPath("large.bin")), "Not moved");
        Assert.AreEqual(FileOperationStatus.Done, fits.Results.Single().Status);
        await UsedAsync(Megabyte / 2);
    }

    [TestMethod]
    public async Task AnEditorsSaveThatAddsTooMuchIsRefused()
    {
        await LimitAliceAsync(1);
        await UploadAsync(Alice, "Homes/alice", "notes.txt", 1000);

        using var smaller = await SaveTextAsync("Homes/alice/notes.txt", "short");
        using var larger = await SaveTextAsync("Homes/alice/notes.txt", new string('x', Megabyte + 10));

        Assert.AreEqual(HttpStatusCode.OK, smaller.StatusCode, await smaller.Content.ReadAsStringAsync(Token));
        Assert.AreEqual((HttpStatusCode)507, larger.StatusCode, await larger.Content.ReadAsStringAsync(Token));
        StringAssert.Contains(await larger.Content.ReadAsStringAsync(Token), "notes.txt");
    }

    [TestMethod]
    public async Task TheSpacesDefaultHoldsUnlessTheAccountHasItsOwn()
    {
        using (var set = await Admin.PutAsJsonAsync($"{Quotas}/default", new QuotaDefaultInput(1), Json, Token))
            Assert.AreEqual(HttpStatusCode.OK, set.StatusCode);
        Assert.AreEqual(Megabyte, (await AliceAsync()).LimitBytes);
        using (var refused = await StartAsync(Alice, "Homes/alice", "big.bin", Megabyte * 2))
            Assert.AreEqual((HttpStatusCode)507, refused.StatusCode);

        var unlimited = await LimitAliceAsync(0);
        using var taken = await StartAsync(Alice, "Homes/alice", "big.bin", Megabyte * 2);

        Assert.IsNull(unlimited.LimitBytes);
        Assert.AreEqual(0, unlimited.OwnLimitMegabytes);
        Assert.AreEqual(HttpStatusCode.Created, taken.StatusCode);
    }

    [TestMethod]
    public async Task ALimitedAccountKeepsItsHomeFolder()
    {
        using (
            var free = await Alice.PutAsJsonAsync($"{V1}/me/home-folder", new HomeFolderInput("ChildDir"), Json, Token)
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, free.StatusCode, "Without a limit, any folder");
        }

        using (var back = await Alice.DeleteAsync($"{V1}/me/home-folder", Token))
            Assert.AreEqual(HttpStatusCode.OK, back.StatusCode);
        await LimitAliceAsync(5);

        using var moved = await Alice.PutAsJsonAsync(
            $"{V1}/me/home-folder",
            new HomeFolderInput("ChildDir"),
            Json,
            Token
        );

        Assert.AreEqual(HttpStatusCode.Conflict, moved.StatusCode);
        StringAssert.Contains(await moved.Content.ReadAsStringAsync(Token), "storage limit");
    }

    private Task<HttpResponseMessage> SaveTextAsync(string path, string text)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"{V1}/files/text?path={Uri.EscapeDataString(path)}")
        {
            Content = JsonContent.Create(new SaveTextRequest(text, TextCodec.Utf8, "lf", "quota"), options: Json),
        };
        request.Headers.TryAddWithoutValidation("If-Match", "*");
        return Admin.SendAsync(request, Token);
    }

    [TestMethod]
    public async Task LimitsAreCheckedAndOnlyAdministratorsSetThem()
    {
        using var negative = await Admin.PutAsJsonAsync($"{Quotas}/{AliceId}", new QuotaLimitInput(-1), Json, Token);
        using var nobody = await Admin.PutAsJsonAsync($"{Quotas}/999999", new QuotaLimitInput(1), Json, Token);
        using var own = await Alice.PutAsJsonAsync($"{Quotas}/{AliceId}", new QuotaLimitInput(0), Json, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, negative.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, nobody.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, own.StatusCode);
    }
}
