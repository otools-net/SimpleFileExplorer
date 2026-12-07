using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// The update that brings links to collections (A3.3): an access database whose public shares lack the column
/// <c>CollectionId</c> and its index gets them, its links keep working, and a new link gives a collection. (SQL Server
/// and PostgreSQL apply the migration <c>PublicShareCollections</c>: their migration tests.)
/// </summary>
[TestClass]
public sealed class SharedCollectionUpgradeTests : SharedTestBase
{
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheColumnAndKeepsItsLinks()
    {
        TestLibrary.RequireSqlite();
        PublicShareInfo before;
        await using (var first = ApiClients.CreateFactory(Library, s => s["Sfe:Shares:Enabled"] = "true"))
        {
            using var admin = await ApiClients.SetUpAsync(first, Token);
            before = await new ShareClient(admin, Token).CreateAsync(new PublicShareInput { Path = "Media" });
        }
        await DowngradeAsync();

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var admin2 = Keep(await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token));
        var shares = new ShareClient(admin2, Token);
        var old = (await shares.GetAsync(before.Id)).Share;
        var oldGuest = Guest(updated, "192.0.2.11");
        await oldGuest.OpenOkAsync(TokenOf(old));
        var reading = await oldGuest.ItemsAsync(old.Id);
        var album = await new CollectionSteps(admin2, Token).CreateAsync("After", [SharedCollectionTests.Photo]);
        var (made, guest) = await OpenedAsync(updated, shares, new() { Collection = album.Id }, "192.0.2.12");
        var page = await guest.ItemsAsync(made.Id);

        Assert.IsNull(old.CollectionId);
        Assert.IsNotEmpty(reading.Items, "The link made before the update still lists its folder");
        Assert.AreEqual(album.Id, (await RowAsync(updated, made.Id)).CollectionId);
        Assert.AreEqual("photo.jpg", page.Items.Single().Name);
    }

    /// <summary>The access database put back as it was before the update: no column for collections.</summary>
    private async Task DowngradeAsync()
    {
        await using var connection = new SqliteConnection(Library.ConnectionString);
        await connection.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            DROP INDEX "IX_PublicShares_TenantId_CollectionId";
            ALTER TABLE "PublicShares" DROP COLUMN "{nameof(PublicShare.CollectionId)}";
            UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.99.0'
            WHERE "Key" = '{ServerProperty.VersionKey}';
            PRAGMA wal_checkpoint(TRUNCATE);
            """;
        await command.ExecuteNonQueryAsync(Token);
    }
}
