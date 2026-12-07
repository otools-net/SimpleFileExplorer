using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;

namespace Otools.Net.Sfe.Tests.Activity;

/// <summary>
/// The grouping of the activity (agents/docs/features/activity.md): what the same person does of the same kind in the
/// same folder goes into one line while it comes within the window of the line's last; anything else starts a line.
/// </summary>
[TestClass]
public sealed class ActivityGroupsTests
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);
    private static readonly DateTime Start = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
    private static readonly FileActor Ana = new(1, "Ana");
    private static readonly FileActor Ben = new(2, "Ben");

    [TestMethod]
    public void TheSameKindByTheSamePersonInTheSameFolderMakesOneLine()
    {
        var groups = new ActivityGroups(Window);

        var rows = Enumerable
            .Range(0, 120)
            .Select(i => groups.Add(News(ActivityKind.Added, Ana, "/lib/Photos", $"p{i}.jpg", Start.AddSeconds(i))))
            .Distinct()
            .ToList();

        var row = rows.Single();
        Assert.AreEqual(120, row.Count);
        Assert.AreEqual(Start.AddSeconds(119), row.At, "The line's time is its last news'");
        CollectionAssert.AreEqual(
            new[] { "p0.jpg", "p1.jpg", "p2.jpg", "p3.jpg", "p4.jpg" },
            ActivityNames.Read(row.Names).ToArray(),
            "The first few names only"
        );
        Assert.AreEqual(ActivityActor.Account, row.Actor);
        Assert.AreEqual(1, row.ActorId);
    }

    [TestMethod]
    public void AnotherPersonKindFolderSourceOrTagStartsAnotherLine()
    {
        var groups = new ActivityGroups(Window);
        var first = groups.Add(News(ActivityKind.Added, Ana, "/lib/A", "a", Start));

        var rows = new[]
        {
            groups.Add(News(ActivityKind.Added, Ben, "/lib/A", "b", Start)),
            groups.Add(News(ActivityKind.Deleted, Ana, "/lib/A", "c", Start)),
            groups.Add(News(ActivityKind.Added, Ana, "/lib/B", "d", Start)),
            groups.Add(News(ActivityKind.Added, null, "/lib/A", "e", Start)),
            groups.Add(News(ActivityKind.Added, new FileActor(null, "A visitor"), "/lib/A", "f", Start)),
            groups.Add(News(ActivityKind.Moved, Ana, "/lib/A", "g", Start) with { From = "/lib/X" }),
            groups.Add(News(ActivityKind.Moved, Ana, "/lib/A", "h", Start) with { From = "/lib/Y" }),
            groups.Add(News(ActivityKind.Tagged, Ana, "/lib/A", "i", Start) with { Detail = "Beach" }),
            groups.Add(News(ActivityKind.Tagged, Ana, "/lib/A", "j", Start) with { Detail = "Snow" }),
            groups.Add(News(ActivityKind.Added, Ana, "/lib/A", "k", Start) with { Folders = true }),
        };

        Assert.AreEqual(rows.Length, rows.Distinct().Count());
        Assert.DoesNotContain(first, rows);
        Assert.AreEqual(ActivityActor.None, rows[3].Actor, "A scan");
        Assert.AreEqual(ActivityActor.Visitor, rows[4].Actor);
        Assert.IsNull(rows[4].ActorId);
        Assert.AreEqual(1, first.Count);
    }

    [TestMethod]
    public void ALineClosesOnceItsWindowHasPassed()
    {
        var groups = new ActivityGroups(Window);

        var first = groups.Add(News(ActivityKind.Deleted, Ana, "/lib/A", "a", Start));
        var within = groups.Add(News(ActivityKind.Deleted, Ana, "/lib/A", "b", Start + Window));
        var later = Start + Window + Window + TimeSpan.FromSeconds(1);
        var after = groups.Add(News(ActivityKind.Deleted, Ana, "/lib/A", "c", later));

        Assert.AreSame(first, within, "Within the window of the line's last news");
        Assert.AreNotSame(first, after);
        Assert.AreEqual(2, first.Count);
        Assert.AreEqual(1, after.Count);
    }

    [TestMethod]
    public void RenamesOfAFolderGroupWhateverTheirOldNames()
    {
        var groups = new ActivityGroups(Window);

        var first = groups.Add(News(ActivityKind.Renamed, Ana, "/lib/A", "new1", Start) with { Detail = "old1" });
        var second = groups.Add(News(ActivityKind.Renamed, Ana, "/lib/A", "new2", Start) with { Detail = "old2" });

        Assert.AreSame(first, second);
        Assert.AreEqual(2, first.Count);
        Assert.AreEqual("old1", first.Detail, "Told only while the line holds one rename");
    }

    [TestMethod]
    public void TooManyOpenLinesCloseTheOldestFirst()
    {
        var groups = new ActivityGroups(Window);
        var oldest = groups.Add(News(ActivityKind.Added, Ana, "/lib/0", "a", Start));
        var newer = groups.Add(News(ActivityKind.Added, Ana, "/lib/1", "a", Start.AddSeconds(1)));

        for (var i = 2; i <= ActivityGroups.MaxOpen; i++)
            groups.Add(News(ActivityKind.Added, Ana, $"/lib/{i}", "a", Start.AddSeconds(2)));

        Assert.AreSame(newer, groups.Add(News(ActivityKind.Added, Ana, "/lib/1", "b", Start.AddSeconds(3))));
        Assert.AreNotSame(oldest, groups.Add(News(ActivityKind.Added, Ana, "/lib/0", "b", Start.AddSeconds(3))));
    }

    private static ActivityNews News(ActivityKind kind, FileActor? actor, string folder, string name, DateTime at) =>
        new(kind, actor, folder, false, 1, [name]) { At = at };
}
