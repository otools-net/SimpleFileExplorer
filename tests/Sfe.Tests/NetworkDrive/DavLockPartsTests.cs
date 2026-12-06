using System.Text;
using Otools.Net.Sfe.Api.Endpoints.WebDav;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// The parts of the network drive's locks on their own: the <c>If</c> header's grammar, <c>Timeout</c>, a LOCK's body,
/// and the lock table (conflicts, expiry, the sweep, caps) on a clock the test moves.
/// </summary>
[TestClass]
public sealed class DavLockPartsTests
{
    [TestMethod]
    public void TheIfHeaderIsReadWithItsGrammar()
    {
        var untagged = DavIfHeader.Parse("(<urn:uuid:a> [\"1-2\"]) (Not <DAV:no-lock>)")!;
        var tagged = DavIfHeader.Parse("<http://h/dav/s/a> (<urn:uuid:a>) (W/\"x\") <\"/dav/s/b\"> ([W/\"x\"])");
        var windows = DavIfHeader.Parse("(<opaquelocktoken:e71d4fae-5dec-22d6-fea5-00a0c91e6be4>)")!;

        Assert.HasCount(2, untagged);
        Assert.IsNull(untagged[0].Resource);
        Assert.AreEqual(new DavIfCondition(false, "urn:uuid:a", null), untagged[0].Conditions[0]);
        Assert.AreEqual(new DavIfCondition(false, null, "\"1-2\""), untagged[0].Conditions[1]);
        Assert.AreEqual(new DavIfCondition(true, "DAV:no-lock", null), untagged[1].Conditions[0]);
        Assert.IsNull(tagged, "an ETag outside brackets is not a condition");
        Assert.AreEqual("opaquelocktoken:e71d4fae-5dec-22d6-fea5-00a0c91e6be4", windows[0].Conditions[0].LockToken);
        var two = DavIfHeader.Parse("<http://h/dav/s/a> (<urn:uuid:a>) </dav/s/b> ([W/\"x\"])")!;
        Assert.AreEqual("http://h/dav/s/a", two[0].Resource);
        Assert.AreEqual("/dav/s/b", two[1].Resource);
        Assert.AreEqual("W/\"x\"", two[1].Conditions[0].ETag);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("()")]
    [DataRow("(<a>")]
    [DataRow("<a>")]
    [DataRow("(<a>) <http://h/x> (<b>)")]
    [DataRow("([\"x\")")]
    [DataRow("(<a b>)")]
    [DataRow("(Not)")]
    [DataRow("x (<a>)")]
    public void AnUnreadableIfHeaderIsRefused(string header) => Assert.IsNull(DavIfHeader.Parse(header));

    [TestMethod]
    public void TheIfHeaderIsBounded()
    {
        var lists = string.Concat(Enumerable.Repeat("(<a>) ", DavIfHeader.MaxLists));
        var conditions = "(" + string.Concat(Enumerable.Repeat("<a> ", DavIfHeader.MaxConditions + 1)) + ")";

        Assert.IsNotNull(DavIfHeader.Parse(lists));
        Assert.IsNull(DavIfHeader.Parse(lists + "(<a>)"));
        Assert.IsNull(DavIfHeader.Parse(conditions));
        Assert.IsNull(DavIfHeader.Parse("(<" + new string('a', DavIfHeader.MaxLength) + ">)"));
    }

    [TestMethod]
    [DataRow("", 3600)]
    [DataRow("Infinite", 3600)]
    [DataRow("Second-30", 30)]
    [DataRow("Second-0", 1)]
    [DataRow("Second-99999999999", 3600)]
    [DataRow("Infinite, Second-30", 3600)]
    [DataRow("Minutes-3, Second-30", 30)]
    [DataRow("nonsense", 3600)]
    public void TheTimeoutIsWhatTheClientAsksAtMostTheLongest(string header, int seconds) =>
        Assert.AreEqual(TimeSpan.FromSeconds(seconds), DavLockTimeouts.Of(header, TimeSpan.FromHours(1)));

    [TestMethod]
    public void ALockBodyGivesItsScopeAndOwner()
    {
        var windows = Info(
            "<D:lockinfo xmlns:D=\"DAV:\"><D:lockscope><D:exclusive/></D:lockscope><D:locktype><D:write/>"
                + "</D:locktype><D:owner><D:href>PC\\ann</D:href></D:owner></D:lockinfo>"
        )!;
        var shared = Info(
            "<lockinfo xmlns=\"DAV:\"><locktype><write/></locktype><lockscope><shared/></lockscope></lockinfo>"
        )!;
        var longOwner = Info(
            "<D:lockinfo xmlns:D=\"DAV:\"><D:lockscope><D:shared/></D:lockscope><D:locktype><D:write/></D:locktype>"
                + "<D:owner><x>"
                + new string('a', 3000)
                + "&lt;</x></D:owner></D:lockinfo>"
        )!;

        Assert.IsTrue(windows.Exclusive);
        StringAssert.Contains(windows.Owner, "PC\\ann");
        StringAssert.Contains(windows.Owner, "xmlns:D=\"DAV:\"");
        Assert.IsFalse(shared.Exclusive);
        Assert.IsNull(shared.Owner);
        Assert.AreEqual(DavLockInfo.MaxOwner, longOwner.Owner!.Length);
        Assert.IsNull(Info("<D:lockinfo xmlns:D=\"DAV:\"><D:lockscope><D:exclusive/></D:lockscope></D:lockinfo>"));
        Assert.IsNull(Info("<!DOCTYPE x [<!ENTITY e \"e\">]><x/>"));
    }

    [TestMethod]
    public void LocksConflictExpireAndAreSwept()
    {
        var clock = new MovingClock();
        var locks = new DavLocks(clock);

        var folder = Lock("A", infinite: true, exclusive: false, clock);
        Assert.AreEqual(DavLockTaking.Taken, locks.Take(1, folder));
        Assert.AreEqual(DavLockTaking.Taken, locks.Take(1, Lock("A/b", false, false, clock)));
        Assert.AreEqual(DavLockTaking.Conflict, locks.Take(1, Lock("A/b/c", false, true, clock)));
        Assert.AreEqual(DavLockTaking.Taken, locks.Take(2, Lock("A/b/c", false, true, clock)), "another space");
        Assert.HasCount(2, locks.Covering(1, "A/b"));
        Assert.HasCount(1, locks.Covering(1, "A/b/c/d"));
        Assert.HasCount(1, locks.Below(1, "A"));
        Assert.IsEmpty(locks.Covering(1, "AB"));

        clock.Now += TimeSpan.FromMinutes(5);
        Assert.IsNotNull(locks.Refresh(1, folder.Token, TimeSpan.FromMinutes(10)));
        clock.Now += TimeSpan.FromMinutes(6);
        Assert.HasCount(1, locks.Covering(1, "A/b"), "the refreshed lock lasts, the other ended");
        clock.Now += TimeSpan.FromMinutes(10);
        Assert.AreEqual(0, locks.CountIn(1), "the sweep dropped every expired lock");
        Assert.AreEqual(0, locks.CountIn(2));
    }

    [TestMethod]
    public void LocksAreCappedPerAccountAndPerSpace()
    {
        var clock = new MovingClock();
        var locks = new DavLocks(clock) { Caps = new DavLockCaps(2, 3) };

        Assert.AreEqual(DavLockTaking.Taken, locks.Take(1, Lock("a", false, true, clock, account: 1)));
        Assert.AreEqual(DavLockTaking.Taken, locks.Take(1, Lock("b", false, true, clock, account: 1)));
        Assert.AreEqual(DavLockTaking.AccountFull, locks.Take(1, Lock("c", false, true, clock, account: 1)));
        Assert.AreEqual(DavLockTaking.Taken, locks.Take(1, Lock("c", false, true, clock, account: 2)));
        Assert.AreEqual(DavLockTaking.SpaceFull, locks.Take(1, Lock("d", false, true, clock, account: 3)));

        locks.ForgetAt(1, "a");
        Assert.AreEqual(DavLockTaking.Taken, locks.Take(1, Lock("d", false, true, clock, account: 1)));
    }

    [TestMethod]
    public void PathsAboveAndBelowAreFound()
    {
        CollectionAssert.AreEqual(new[] { "a/b", "a", "" }, DavLockPaths.Above("a/b/c").ToArray());
        Assert.IsEmpty(DavLockPaths.Above(""));
        Assert.IsTrue(DavLockPaths.IsBelow("a/b", "a"));
        Assert.IsTrue(DavLockPaths.IsBelow("a", ""));
        Assert.IsFalse(DavLockPaths.IsBelow("ab", "a"));
        Assert.IsFalse(DavLockPaths.IsBelow("a", "a"));
    }

    private static DavLockInfo? Info(string xml) => DavLockInfo.Parse(Encoding.UTF8.GetBytes(xml));

    private static DavLock Lock(string path, bool infinite, bool exclusive, MovingClock clock, int account = 1) =>
        new(
            "urn:uuid:" + Guid.NewGuid(),
            new DavLockScope(path, infinite, exclusive),
            new DavLockHolder(account, null, null),
            TimeSpan.FromMinutes(10),
            clock.Now + TimeSpan.FromMinutes(10)
        );

    private sealed class MovingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
