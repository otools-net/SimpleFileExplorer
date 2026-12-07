using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Accounts.Quotas;

/// <summary>
/// The update that brings storage limits: an access database without their table and the spaces' default column gets
/// them, every account starts without a limit, and the home folders are counted. (SQL Server and PostgreSQL apply the
/// migration <c>StorageQuotas</c>: their migration tests.)
/// </summary>
[TestClass]
public sealed class QuotaUpgradeTests : QuotaTestBase
{
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTableAndNoLimit()
    {
        TestLibrary.RequireSqlite();
        await UploadAsync(Alice, "Homes/alice", "a.bin", 3000);
        await DowngradeAsync();

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var admin = Keep(await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token));
        var deadline = DateTime.UtcNow + SlowWork.Limit(10);
        QuotaList list;
        while (
            (list = await GetAsync<QuotaList>(admin, Quotas, Token)).Accounts.Single(a => a.UserId == AliceId).UsedBytes
            != 3000
        )
        {
            if (DateTime.UtcNow > deadline)
                Assert.Fail("Alice's home folder was not counted after the update.");
            await Task.Delay(50, Token);
        }
        using var limited = await admin.PutAsJsonAsync($"{Quotas}/default", new QuotaDefaultInput(5), Json, Token);

        Assert.IsNull(list.DefaultMegabytes);
        Assert.IsTrue(list.Accounts.All(a => a.LimitBytes is null), "No limit until an administrator sets one");
        Assert.AreEqual(HttpStatusCode.OK, limited.StatusCode);
        Assert.AreEqual(5, (await limited.Content.ReadFromJsonAsync<QuotaList>(Json, Token))!.DefaultMegabytes);
    }

    /// <summary>The access database as it was before storage limits: no table, no column, an older version.</summary>
    private async Task DowngradeAsync()
    {
        await using var connection = new SqliteConnection(Library.ConnectionString);
        await connection.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            DROP TABLE "StorageQuotas";
            ALTER TABLE "Tenants" DROP COLUMN "DefaultQuotaMegabytes";
            UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.99.0'
            WHERE "Key" = '{ServerProperty.VersionKey}';
            PRAGMA wal_checkpoint(TRUNCATE);
            """;
        await command.ExecuteNonQueryAsync(Token);
    }
}
