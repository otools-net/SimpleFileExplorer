using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// The second step's core (audit B3, plan 5.3a): <see cref="Totp"/> against RFC 6238's own vectors, base 32, and
/// <see cref="SecondSteps"/>: set up, confirmed, each code once, each recovery code once, turned off.
/// </summary>
[TestClass]
public sealed class TotpTests
{
    /// <summary>RFC 6238 appendix B: the SHA-1 secret and its 8-digit codes at these times.</summary>
    private static readonly byte[] RfcSecret = Encoding.ASCII.GetBytes("12345678901234567890");

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    [DataRow(59L, "94287082")]
    [DataRow(1111111109L, "07081804")]
    [DataRow(1111111111L, "14050471")]
    [DataRow(1234567890L, "89005924")]
    [DataRow(2000000000L, "69279037")]
    [DataRow(20000000000L, "65353130")]
    public void TheCodesAreTheRfcs(long unixTime, string code)
    {
        var step = Totp.StepOf(DateTimeOffset.FromUnixTimeSeconds(unixTime));

        Assert.AreEqual(code, Totp.Code(RfcSecret, step, digits: 8));
    }

    [TestMethod]
    public void ACodeMatchesItsStepAndOneEachSideOnlyOnceAndOnlyAfterTheLastUsed()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var step = Totp.StepOf(now);
        var secret = Totp.NewSecret();

        Assert.AreEqual(step, Totp.Match(secret, Totp.Code(secret, step), now, null));
        Assert.AreEqual(
            step - 1,
            Totp.Match(secret, Totp.Code(secret, step - 1), now, null),
            "A clock a little behind"
        );
        Assert.IsNull(Totp.Match(secret, Totp.Code(secret, step - 2), now, null), "Too old");
        Assert.IsNull(Totp.Match(secret, Totp.Code(secret, step), now, step), "Taken once only");
        Assert.AreEqual(
            step,
            Totp.Match(secret, Totp.Code(secret, step)[..3] + " " + Totp.Code(secret, step)[3..], now, null)
        );
        Assert.IsNull(Totp.Match(secret, "12345", now, null));
    }

    [TestMethod]
    public void Base32GoesBothWays()
    {
        var bytes = Encoding.ASCII.GetBytes("Hello!Þ");

        Assert.AreEqual("JBSWY3DPEE", Base32.Encode(Encoding.ASCII.GetBytes("Hello!")));
        CollectionAssert.AreEqual(bytes, Base32.Decode(Base32.Encode(bytes)));
        CollectionAssert.AreEqual(Encoding.ASCII.GetBytes("Hello!"), Base32.Decode("jbsw y3dp-ee"));
        Assert.IsNull(Base32.Decode("not base 32!"));
    }

    [TestMethod]
    public async Task ASecondStepIsSetUpConfirmedCheckedAndTurnedOff()
    {
        using var library = new TestLibrary();
        await using var factory = ApiClients.CreateFactory(library);
        using var admin = await ApiClients.SetUpAsync(factory, Token);
        var steps = factory.Services.GetRequiredService<SecondSteps>();
        var userId = (await factory.Services.GetRequiredService<AccessService>().GetUsersAsync(null, Token))
            .Single()
            .Id;

        var setup = (await steps.BeginAsync(userId, ApiClients.AdminName, Token))!;
        var secret = Base32.Decode(setup.Secret)!;
        var step = Totp.StepOf(DateTimeOffset.UtcNow);
        var wrongFirst = await steps.ConfirmAsync(userId, "000000", Token);
        var off = await steps.IsOnAsync(userId, Token);
        var codes = (await steps.ConfirmAsync(userId, Totp.Code(secret, step), Token))!;
        var again = await steps.CheckAsync(userId, Totp.Code(secret, step), Token);
        var next = await steps.CheckAsync(userId, Totp.Code(secret, step + 1), Token);
        var recovery = await steps.CheckAsync(userId, codes[0].ToUpperInvariant().Replace("-", " "), Token);
        var recoveryAgain = await steps.CheckAsync(userId, codes[0], Token);
        var left = await steps.RecoveryCodesLeftAsync(userId, Token);
        var secondSetup = await steps.BeginAsync(userId, ApiClients.AdminName, Token);
        var turnedOff = await steps.TurnOffAsync(userId, Token);

        StringAssert.StartsWith(setup.Address, "otpauth://totp/SFE:admin?secret=");
        Assert.IsNull(wrongFirst);
        Assert.IsFalse(off, "Not on before a code confirms it");
        Assert.HasCount(SecondSteps.RecoveryCodeCount, codes);
        Assert.AreEqual(SecondStepCheck.Wrong, again, "The code that confirmed it is used");
        Assert.AreEqual(SecondStepCheck.Code, next);
        Assert.AreEqual(SecondStepCheck.RecoveryCode, recovery);
        Assert.AreEqual(SecondStepCheck.Wrong, recoveryAgain, "Each recovery code once");
        Assert.AreEqual(SecondSteps.RecoveryCodeCount - 1, left);
        Assert.IsNull(secondSetup, "Turned off first before another is set up");
        Assert.IsTrue(turnedOff);
        Assert.IsFalse(await steps.IsOnAsync(userId, Token));
    }
}
