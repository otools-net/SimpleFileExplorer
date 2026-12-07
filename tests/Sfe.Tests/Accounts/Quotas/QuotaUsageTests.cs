using System.Net;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Accounts.Quotas;

/// <summary>
/// What each account's home folder holds (F5.1, agents/docs/features/quotas.md): counted from the index, kept up to
/// date by what SFE writes, moves and deletes, and counted again after a scan or when an administrator asks.
/// </summary>
[TestClass]
public sealed class QuotaUsageTests : QuotaTestBase
{
    [TestMethod]
    public async Task UploadsAndDeletesMoveTheCount()
    {
        Assert.AreEqual("Homes/alice", (await AliceAsync()).Home);
        await UsedAsync(0);

        await UploadAsync(Alice, "Homes/alice", "a.bin", 3000);
        await UploadAsync(Alice, "Homes/alice", "Trip/b.bin", 2000);
        await UsedAsync(5000);

        await DeleteAsync(Alice, "Homes/alice/a.bin");
        await UsedAsync(2000);
    }

    [TestMethod]
    public async Task CopiesInAndMovesOutCount()
    {
        await UploadAsync(Admin, "", "shared.bin", 4000);
        await UploadAsync(Alice, "Homes/alice", "own.bin", 1000);
        await UsedAsync(1000);

        var copy = await JobAsync(Admin, new FileJobRequest(FileJobKind.Copy, ["shared.bin"], "Homes/alice"));
        Assert.IsTrue(
            copy.Results.All(r => r.Status == Core.Files.FileChanges.FileOperationStatus.Done),
            string.Join(", ", copy.Results.Select(r => r.Message))
        );
        await UsedAsync(5000);

        await JobAsync(Admin, new FileJobRequest(FileJobKind.Move, ["Homes/alice/own.bin"], ""));
        await UsedAsync(4000);
    }

    [TestMethod]
    public async Task OnlyTheHomeFolderCounts()
    {
        await UploadAsync(Alice, "Homes/alice", "mine.bin", 1000);
        await UploadAsync(Admin, "Homes", "beside.bin", 7000);
        await UploadAsync(Admin, "", "elsewhere.bin", 9000);

        await UsedAsync(1000);
        Assert.IsNull((await ListAsync()).Accounts.Single(a => a.UserName == "admin").Home, "No home: nothing counted");
    }

    [TestMethod]
    public async Task FilesAddedOutsideSfeCountAfterAScan()
    {
        Library.AddFile("Homes/alice/outside.bin", 6000);
        await UsedAsync(0);

        await ScanAsync();

        await UsedAsync(6000);
    }

    [TestMethod]
    public async Task CountAgainCorrectsTheStoredCount()
    {
        TestLibrary.RequireSqlite();
        await UploadAsync(Alice, "Homes/alice", "a.bin", 3000);
        await UsedAsync(3000);
        await using (var connection = new SqliteConnection(Library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = """UPDATE "StorageQuotas" SET "UsedBytes" = 123456""";
            Assert.AreEqual(1, await command.ExecuteNonQueryAsync(Token));
        }

        using (var asked = await Admin.PostAsync($"{Quotas}/count", null, Token))
            Assert.AreEqual(HttpStatusCode.Accepted, asked.StatusCode);

        await UsedAsync(3000);
    }

    [TestMethod]
    public async Task AnAccountSeesItsOwnStorage()
    {
        await LimitAliceAsync(10);
        await UploadAsync(Alice, "Homes/alice", "a.bin", 3000);
        await UsedAsync(3000);

        var own = await GetAsync<Api.Endpoints.UserAccounts.OwnQuota>(Alice, $"{V1}/me/quota", Token);

        Assert.AreEqual("Homes/alice", own.Home);
        Assert.AreEqual(3000, own.UsedBytes);
        Assert.AreEqual(10L * 1024 * 1024, own.LimitBytes);
        using var refused = await Alice.GetAsync(Quotas, Token);
        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode, "Only administrators see everyone's");
    }
}
