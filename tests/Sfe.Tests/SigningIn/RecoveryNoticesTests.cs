using Otools.Net.Sfe.Api.Security.SignInSteps;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Asks for an account's recovery reach the log at most once a minute (<see cref="RecoveryNotices"/>, audit B4):
/// anyone may ask, again and again.
/// </summary>
[TestClass]
public sealed class RecoveryNoticesTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void ANewCodeIsAlwaysToldItsRepeatsOnceAMinute()
    {
        var clock = new SettableClock(Start);
        var notices = new RecoveryNotices(clock);

        notices.NewCode("admin");
        var right = notices.LogRepeat("ADMIN");
        clock.Now = Start.AddSeconds(59);
        var stillWithin = notices.LogRepeat("admin");
        clock.Now = Start.AddMinutes(1);
        var aMinuteOn = notices.LogRepeat("admin");
        var again = notices.LogRepeat("admin");

        Assert.IsFalse(right, "The new code was just logged; names are matched whatever the case");
        Assert.IsFalse(stillWithin);
        Assert.IsTrue(aMinuteOn);
        Assert.IsFalse(again);
        Assert.IsTrue(notices.LogRepeat("other-admin"), "Each name is counted apart");
    }

    [TestMethod]
    public void AsksForOtherNamesAreToldOnceAMinuteWithHowManyWereLeftOut()
    {
        var clock = new SettableClock(Start);
        var notices = new RecoveryNotices(clock);

        var first = notices.LogOther();
        var leftOut = Enumerable.Range(0, 30).Select(_ => notices.LogOther()).ToList();
        clock.Now = Start.AddMinutes(1);
        var next = notices.LogOther();

        Assert.AreEqual(0, first);
        Assert.IsTrue(leftOut.All(each => each is null));
        Assert.AreEqual(30, next);
    }

    private sealed class SettableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
