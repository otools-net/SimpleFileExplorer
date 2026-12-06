using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// The update that brings links that receive files (agents/docs/features/file-drop.md): an access database whose
/// public shares lack the columns of drop links gets them, its links keep working, and a new link receives files.
/// (SQL Server and PostgreSQL apply the migration <c>PublicShareDrops</c>: their migration tests.)
/// </summary>
[TestClass]
public sealed class SharedDropUpgradeTests : SharedTestBase
{
    private static readonly string[] DropColumns =
    [
        nameof(PublicShare.DropLimit),
        nameof(PublicShare.DropFileLimit),
        nameof(PublicShare.DroppedBytes),
        nameof(PublicShare.DroppedFiles),
        nameof(PublicShare.DropsTold),
        nameof(PublicShare.LastDropped),
    ];

    [TestMethod]
    public async Task AnUpdatedInstallGetsTheColumnsAndKeepsItsLinks()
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
        var guest = Guest(updated);
        await guest.OpenOkAsync(TokenOf(old));
        var reading = await guest.ItemsAsync(old.Id);
        var (drop, dropGuest) = await OpenedAsync(updated, shares, SharedDropTests.Drop("Media"), "192.0.2.12");
        var sent = await dropGuest.SendAsync(drop.Id, "after-update.txt", Encoding.UTF8.GetBytes("new"));

        Assert.AreEqual((0, 0L, (long?)null), (old.DroppedFiles, old.DroppedBytes, old.DropLimit));
        Assert.IsNotEmpty(reading.Items, "The link made before the update still lists its folder");
        Assert.AreEqual(HttpStatusCode.NoContent, sent.Status, sent.Body);
        Assert.AreEqual(1, (await RowAsync(updated, drop.Id)).DroppedFiles);
    }

    /// <summary>The access database put back as it was before the update: no columns of drop links.</summary>
    private async Task DowngradeAsync()
    {
        await using var connection = new SqliteConnection(Library.ConnectionString);
        await connection.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        var drops = string.Concat(DropColumns.Select(c => $"ALTER TABLE \"PublicShares\" DROP COLUMN \"{c}\";\n"));
        command.CommandText = $"""
            {drops}
            UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.99.0'
            WHERE "Key" = '{ServerProperty.VersionKey}';
            PRAGMA wal_checkpoint(TRUNCATE);
            """;
        await command.ExecuteNonQueryAsync(Token);
    }
}
