using System.Net;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Webhooks;

/// <summary>
/// The update that brings webhooks: an access database without their tables gets them, and the Administrators group
/// of each space (only it) gets their right once. (SQL Server and PostgreSQL apply the migration <c>Webhooks</c>:
/// their migration tests.)
/// </summary>
[TestClass]
public sealed class WebhookUpgradeTests : WebhookTestBase
{
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTablesAndItsAdministratorsTheRight()
    {
        TestLibrary.RequireSqlite();
        await using (var first = ApiClients.CreateFactory(Library))
            (await ApiClients.SetUpAsync(first, Token)).Dispose();
        await DowngradeAsync();

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var admin = Keep(await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token));
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups", Token);
        var created = await CreateAsync(admin);
        using var test = await admin.PostAsync($"{Hooks}/{created.Webhook.Id}/test", null, Token);

        Assert.Contains(Rights.ManageWebhooks, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.ManageWebhooks, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.DoesNotContain(Rights.ManageWebhooks, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
        Assert.AreEqual(HttpStatusCode.Accepted, test.StatusCode);
    }

    /// <summary>The access database as it was before webhooks: no tables, no right, an older version.</summary>
    private async Task DowngradeAsync()
    {
        await using var connection = new SqliteConnection(Library.ConnectionString);
        await connection.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            DROP TABLE "WebhookDeliveries";
            DROP TABLE "Webhooks";
            DELETE FROM "GroupRights" WHERE "Right" = '{Rights.ManageWebhooks}';
            UPDATE "Tenants" SET "RightsRevision" = 23;
            UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.99.0'
            WHERE "Key" = '{ServerProperty.VersionKey}';
            PRAGMA wal_checkpoint(TRUNCATE);
            """;
        await command.ExecuteNonQueryAsync(Token);
    }
}
