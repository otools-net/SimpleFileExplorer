using System.Text.Json;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access.SingleSignOn;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// The parts of single sign-on that need no server: pending sign-ins (once, late, too many), the return path after
/// sign-in, the person read from the provider's claims, the PKCE challenge.
/// </summary>
[TestClass]
public sealed class SingleSignOnPartsTests
{
    [TestMethod]
    public void APendingSignInIsTakenOnceAndNotAfterItsTime()
    {
        var clock = new ShiftedClock();
        var pending = new PendingSingleSignOns(clock);
        pending.Add(SignIn("first", pending.NewExpiry()));
        pending.Add(SignIn("late", pending.NewExpiry()));

        var taken = pending.Take("first");
        var again = pending.Take("first");
        clock.Shift = PendingSingleSignOns.Lifetime + TimeSpan.FromSeconds(1);
        var late = pending.Take("late");

        Assert.IsNotNull(taken);
        Assert.IsNull(again);
        Assert.IsNull(late);
        Assert.IsNull(pending.Take(null));
    }

    [TestMethod]
    public void NoMoreThanTheLimitWait()
    {
        var pending = new PendingSingleSignOns(TimeProvider.System);
        for (var i = 0; i < PendingSingleSignOns.MaxPending; i++)
            Assert.IsTrue(pending.Add(SignIn($"s{i}", pending.NewExpiry())));

        Assert.IsFalse(pending.Add(SignIn("one-more", pending.NewExpiry())));
    }

    [TestMethod]
    public void OnlyAPathOfTheAppIsKeptToReturnTo()
    {
        string?[] foreign = [null, "", "browse", "//evil.example", "/\\evil.example", "https://evil.example/", "/a\nb"];

        Assert.AreEqual("/browse/Media?x=1", SingleSignOnStartQuery.LocalPath("/browse/Media?x=1"));
        Assert.AreEqual("/", SingleSignOnStartQuery.LocalPath("/"));
        foreach (var path in foreign)
            Assert.AreEqual("/", SingleSignOnStartQuery.LocalPath(path), path);
    }

    [TestMethod]
    public void ThePersonIsReadFromTheClaimsAndTheUserInfoOfTheSameSubjectOnly()
    {
        using var token = JsonDocument.Parse(
            """
            {"sub":"s1","preferred_username":" ann\u0007 ","email":"ann@example.com","email_verified":"true",
            "roles":"a, b c"}
            """
        );
        using var info = JsonDocument.Parse("""{"sub":"s1","name":"Ann","roles":["x","X","y"]}""");
        using var stranger = JsonDocument.Parse("""{"sub":"s2","name":"Mallory","email_verified":false}""");

        var read = OidcClaims.IdentityOf("https://idp", token.RootElement, info.RootElement, "roles");
        var ignored = OidcClaims.IdentityOf("https://idp", token.RootElement, stranger.RootElement, "roles");
        var noGroups = OidcClaims.IdentityOf("https://idp", token.RootElement, null, null);

        Assert.AreEqual(("ann", "Ann", true), (read.UserName, read.DisplayName, read.EmailVerified));
        CollectionAssert.AreEqual(new[] { "x", "y" }, read.Groups.ToArray());
        Assert.AreEqual((null, true), (ignored.DisplayName, ignored.EmailVerified));
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, ignored.Groups.ToArray());
        Assert.IsEmpty(noGroups.Groups);
    }

    [TestMethod]
    public void TheChallengeIsRfc7636s()
    {
        // RFC 7636, appendix B.
        Assert.AreEqual(
            "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
            OidcSignIns.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")
        );
    }

    private static PendingOidcSignIn SignIn(string state, DateTimeOffset expires) =>
        new(state, "nonce", "verifier", "https://sfe/api/session/sso/callback", "/", false, expires);

    private sealed class ShiftedClock : TimeProvider
    {
        public TimeSpan Shift { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Shift;
    }
}
