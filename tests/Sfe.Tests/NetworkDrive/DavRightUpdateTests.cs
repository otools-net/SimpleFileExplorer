using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// An install before the network drive gets its right once: the Administrators group of each space only (the owner's
/// choice, 2026-12-06), never the Users or Guests groups. Nothing else changes: WebDAV stays off.
/// </summary>
[TestClass]
public sealed class DavRightUpdateTests : DavTestBase
{
    [TestMethod]
    public async Task AnUpdatedInstallGivesTheRightToItsAdministratorsOnly()
    {
        TestLibrary.RequireSqlite();
        await using (var factory = ApiClients.CreateFactory(Library))
            (await ApiClients.SetUpAsync(factory, Token)).Dispose();
        await using (var connection = new SqliteConnection(Library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.WebDav}';
                UPDATE "Tenants" SET "RightsRevision" = 21;
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.87.0'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        var updated = Keep(ApiClients.CreateFactory(Library));
        await ApiClients.MigrateAsync(updated, Token);
        var admin = Keep(await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token));
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups", Token);

        Assert.Contains(Rights.WebDav, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.WebDav, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.DoesNotContain(Rights.WebDav, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
    }
}
