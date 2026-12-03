using Otools.Net.Sfe.Api.Security.SignInSteps;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// <see cref="PasswordResetLimits"/> (plan 3.2): one account's mailbox gets a reset message at most once a minute and
/// <see cref="PasswordResetLimits.PerHour"/> times an hour, whatever the case of the name asked.
/// </summary>
[TestClass]
public sealed class PasswordResetLimitsTests
{
    [TestMethod]
    public void OneMessageAMinuteAndFiveAnHourPerAccount()
    {
        var clock = new SettableClock();
        var limits = new PasswordResetLimits(clock);
        var allowed = new List<bool>();

        for (var minute = 0; minute < 6; minute++)
        {
            allowed.Add(limits.Allows("ann"));
            if (allowed[^1])
                limits.Sent("ann");
            clock.Advance(TimeSpan.FromSeconds(30));
            allowed.Add(limits.Allows("ANN"));
            clock.Advance(TimeSpan.FromSeconds(31));
        }
        var otherAccount = limits.Allows("bob");
        clock.Advance(TimeSpan.FromHours(1));

        CollectionAssert.AreEqual(
            new[] { true, false, true, false, true, false, true, false, true, false, false, false },
            allowed
        );
        Assert.IsTrue(otherAccount);
        Assert.IsTrue(limits.Allows("Ann"), "an hour after the first messages");
    }

    private sealed class SettableClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
