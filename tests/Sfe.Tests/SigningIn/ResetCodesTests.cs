using Otools.Net.Sfe.Core.Access.Passwords;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// <see cref="ResetCodes"/>: one code per account and kind, the same until it expires, used once, and void once the
/// account's stamp changed when it was tied to one.
/// </summary>
[TestClass]
public sealed class ResetCodesTests
{
    private readonly SettableClock _clock = new();

    [TestMethod]
    public void ACodeIsTheSameUntilItExpiresThenANewOne()
    {
        var codes = new ResetCodes(_clock);

        var (first, firstNew) = codes.Issue(ResetKind.Mail, 2, "ann", TimeSpan.FromMinutes(30));
        var (again, againNew) = codes.Issue(ResetKind.Mail, 2, "ann", TimeSpan.FromMinutes(30));
        _clock.Advance(TimeSpan.FromMinutes(30));
        var expired = codes.Check(ResetKind.Mail, 2, first.Code);
        var (next, nextNew) = codes.Issue(ResetKind.Mail, 2, "ann", TimeSpan.FromMinutes(30));

        Assert.AreEqual((true, false, true), (firstNew, againNew, nextNew));
        Assert.AreSame(first, again);
        Assert.IsNull(expired);
        Assert.AreNotEqual(first.Code, next.Code);
    }

    [TestMethod]
    public void ACodeWorksOnceForItsAccountAndKindOnly()
    {
        var codes = new ResetCodes(_clock);
        var (mail, _) = codes.Issue(ResetKind.Mail, 2, "ann", TimeSpan.FromMinutes(30));
        var (console, _) = codes.Issue(ResetKind.Console, 2, "ann", TimeSpan.FromMinutes(15));

        Assert.IsNull(codes.Check(ResetKind.Mail, 3, mail.Code));
        Assert.IsNull(codes.Check(ResetKind.Console, 2, mail.Code));
        Assert.AreSame(mail, codes.Check(ResetKind.Mail, 2, mail.Code.ToLowerInvariant()));
        Assert.IsTrue(codes.Use(mail));
        Assert.IsFalse(codes.Use(mail));
        Assert.IsNull(codes.Check(ResetKind.Mail, 2, mail.Code));
        Assert.AreSame(console, codes.Check(ResetKind.Console, 2, console.Code));
    }

    [TestMethod]
    public void ACodeTiedToAStampStopsWhenTheStampChanges()
    {
        var codes = new ResetCodes(_clock);
        var (code, _) = codes.Issue(ResetKind.Mail, 2, "ann", TimeSpan.FromMinutes(30), "stamp-1");

        Assert.AreSame(code, codes.Check(ResetKind.Mail, 2, code.Code, "stamp-1"));
        Assert.IsNull(codes.Check(ResetKind.Mail, 2, code.Code, "stamp-2"));
        Assert.IsTrue(codes.Issue(ResetKind.Mail, 2, "ann", TimeSpan.FromMinutes(30), "stamp-2").New);
    }

    private sealed class SettableClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
