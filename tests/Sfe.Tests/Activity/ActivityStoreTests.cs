using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Activity;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Tests.Infrastructure;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Otools.Net.Sfe.Tests.Activity;

/// <summary>
/// The activity's table: pruned by age and count, its cursors, the cost of taking an operation, and the update that
/// brings it to an existing install.
/// </summary>
[TestClass]
public sealed class ActivityStoreTests : ActivityTestBase
{
    [TestMethod]
    public async Task PruningRemovesLinesOlderThanTheSpaceKeepsAndBeyondTheCount()
    {
        var factory = Factory(settings => settings["Sfe:Files:Activity:RetentionDays"] = "30");
        await ApiClients.SetUpAsync(factory, Token);
        var library = await LibraryAsync(factory);
        var now = DateTime.UtcNow;
        await using (var db = await DbAsync(library))
        {
            db.ActivityEntries.Add(Line(now.AddDays(-31), "old"));
            for (var i = 0; i < 5; i++)
                db.ActivityEntries.Add(Line(now.AddMinutes(-i), $"new{i}"));
            await db.SaveChangesAsync(Token);
        }

        var store = library.GetRequiredService<ActivityStore>();
        var byAge = await store.PruneAsync(Token);
        var byCount = await store.PruneAsync(3, Token);

        await using var after = await DbAsync(library);
        var left = await after.ActivityEntries.OrderByDescending(a => a.At).Select(a => a.Names).ToListAsync(Token);
        Assert.AreEqual(1, byAge);
        Assert.AreEqual(2, byCount);
        CollectionAssert.AreEqual(new[] { "[\"new0\"]", "[\"new1\"]", "[\"new2\"]" }, left);
    }

    [TestMethod]
    public void ACursorIsReadBackAndAnythingElseIsNone()
    {
        var cursor = new ActivityCursor(new DateTime(2026, 12, 7, 10, 0, 0, 123, DateTimeKind.Utc), 42);

        Assert.AreEqual(cursor, ActivityCursor.Parse(cursor.ToString()));
        Assert.IsNull(ActivityCursor.Parse("x-1"));
        Assert.IsNull(ActivityCursor.Parse("1-2-3"));
        Assert.IsNull(ActivityCursor.Parse("-1-2"));
        Assert.IsNull(ActivityCursor.Parse(null));
    }

    [TestMethod]
    public async Task TakingAnOperationOfManyItemsCostsAlmostNothingAndQueuesALineAFolder()
    {
        var factory = Factory();
        await ApiClients.SetUpAsync(factory, Token);
        var library = await LibraryAsync(factory);
        var recorder = library.GetRequiredService<ActivityRecorder>();
        var items = Enumerable
            .Range(0, 100_000)
            .Select(i => new ActivityItem(Library.FullPath($"Big/{i % 4}/f{i}.jpg"), false, Library.FullPath("Old/x")))
            .ToList();

        var watch = Stopwatch.StartNew();
        recorder.Items(ActivityKind.Moved, new FileActor(null, "A visitor"), items);
        watch.Stop();
        await FlushAsync(factory);

        await using var db = await DbAsync(library);
        var lines = await db.ActivityEntries.Where(a => a.Kind == ActivityKind.Moved).ToListAsync(Token);
        Assert.HasCount(4, lines, "One line per folder");
        Assert.IsTrue(lines.All(l => l.Count == 25_000 && l.Actor == ActivityActor.Visitor));
        Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(2), $"Taking 100,000 items took {watch.Elapsed}");
    }

    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTableAndTheRight()
    {
        TestLibrary.RequireSqlite();
        await using (var factory = ApiClients.CreateFactory(Library))
            await ApiClients.SetUpAsync(factory, Token);
        await using (var connection = new SqliteConnection(Library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                DROP TABLE "ActivityEntries";
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.ViewActivity}';
                UPDATE "Tenants" SET "RightsRevision" = 25;
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.87.0'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var admin = await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token);
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        await PostOkAsync(admin, $"{V1}/files/folders", new { path = "", name = "After the update" });
        var list = await ReadAsync(updated, admin, ready: l => l.Items.Count == 1);
        admin.Dispose();

        Assert.AreEqual("After the update", list.Items.Single().Names.Single());
        Assert.Contains(Rights.ViewActivity, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.Contains(Rights.ViewActivity, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.ViewActivity, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
    }

    private static ActivityEntry Line(DateTime at, string name) =>
        new()
        {
            Kind = ActivityKind.Added,
            Folder = "/somewhere",
            Actor = ActivityActor.None,
            Count = 1,
            Names = ActivityNames.Merge(null, [name]),
            At = at,
        };

    private Task<SfeDbContext> DbAsync(IServiceProvider library) =>
        library.GetRequiredService<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token);
}
