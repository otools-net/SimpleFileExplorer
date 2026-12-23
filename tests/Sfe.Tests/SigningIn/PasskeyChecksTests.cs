using System.Buffers.Text;
using System.Text.Json.Nodes;
using Otools.Net.Sfe.Core.Access.Passkeys;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// WebAuthn's checks on their own (<see cref="WebAuthnChecks"/>, <see cref="CborDecoder"/>,
/// <see cref="SignCounters"/>): each refusal of the routes for the reason it names (the routes answer the same sentence
/// to every refusal).
/// </summary>
[TestClass]
public sealed class PasskeyChecksTests
{
    private const string Challenge = "c2VydmVyLWNoYWxsZW5nZQ";
    private static readonly PasskeyParty Party = new(PasskeyCalls.RpId, PasskeyCalls.Origin);

    [TestMethod]
    public void ARegistrationGivesTheCredentialAndItsKeyChecksSignatures()
    {
        using var key = PasskeyCalls.Authenticator();

        var made = Register(key);
        var count = Sign(key, made.PublicKey);

        CollectionAssert.AreEqual(key.CredentialId, made.CredentialId);
        Assert.AreEqual(0u, count);
    }

    [TestMethod]
    [DataRow("https://evil.example", PasskeyCalls.RpId, "origin", DisplayName = "origin")]
    [DataRow(PasskeyCalls.Origin, "evil.example", "another site", DisplayName = "RP ID")]
    public void ARegistrationForAnotherSiteIsRefused(string origin, string rpId, string reason)
    {
        using var key = new SoftAuthenticator(origin, rpId);

        var refused = Refused(() => Register(key));

        StringAssert.Contains(refused, reason);
    }

    [TestMethod]
    public void EachCheckOfAnAssertionSaysWhy()
    {
        using var key = PasskeyCalls.Authenticator();
        var publicKey = Register(key).PublicKey;
        using var other = PasskeyCalls.Authenticator();
        var otherKey = Register(other).PublicKey;

        key.UserVerified = false;
        var unverified = Refused(() => Sign(key, publicKey));
        key.UserVerified = true;
        key.Origin = "https://files.example.com:8443";
        var port = Refused(() => Sign(key, publicKey));
        key.Origin = PasskeyCalls.Origin;
        key.TypeOverride = ClientData.Create;
        var type = Refused(() => Sign(key, publicKey));
        key.TypeOverride = null;
        var signature = Refused(() => Sign(key, otherKey));
        var challenge = Refused(() =>
            WebAuthnChecks.CheckAssertion(Party, "another", Assertion(key.Get(Options()), true), publicKey)
        );

        StringAssert.Contains(unverified, "did not verify its user");
        StringAssert.Contains(port, "origin");
        StringAssert.Contains(type, "webauthn.create");
        StringAssert.Contains(signature, "signature is wrong");
        StringAssert.Contains(challenge, "challenge");
    }

    [TestMethod]
    public void TheCountersRule()
    {
        Assert.AreEqual(SignCounterCheck.Fine, SignCounters.Check(0, 0));
        Assert.AreEqual(SignCounterCheck.Fine, SignCounters.Check(4, 5));
        Assert.AreEqual(SignCounterCheck.WentBack, SignCounters.Check(5, 5));
        Assert.AreEqual(SignCounterCheck.BackToZero, SignCounters.Check(5, 0));
    }

    [TestMethod]
    [DataRow("a1", DisplayName = "map cut short")]
    [DataRow("f93c00", DisplayName = "a float")]
    [DataRow("c11a00000000", DisplayName = "a tag")]
    [DataRow("5f", DisplayName = "an indefinite length")]
    [DataRow("a201010102", DisplayName = "a key twice")]
    [DataRow("5bffffffffffffffff", DisplayName = "a huge length")]
    [DataRow("1bffffffffffffffff", DisplayName = "an integer past long")]
    [DataRow("0000", DisplayName = "bytes after the item")]
    public void CborOutsideWebAuthnsPartIsRefused(string hex)
    {
        Assert.ThrowsExactly<FormatException>(() => CborDecoder.DecodeWhole(Convert.FromHexString(hex)));
    }

    [TestMethod]
    public void CborNestedTooDeepIsRefused()
    {
        var deep = Convert.FromHexString(string.Concat(Enumerable.Repeat("81", 20)) + "00");

        Assert.ThrowsExactly<FormatException>(() => CborDecoder.DecodeWhole(deep));
    }

    private static NewPasskey Register(SoftAuthenticator key)
    {
        var options = Options();
        options["user"] = new JsonObject { ["id"] = Base64Url.EncodeToString([1, 2, 3]) };
        var response = key.Create(options)["response"]!;
        var clientData = Base64Url.DecodeFromChars(response["clientDataJSON"]!.GetValue<string>());
        var attestation = Base64Url.DecodeFromChars(response["attestationObject"]!.GetValue<string>());
        return WebAuthnChecks.CheckRegistration(Party, WebAuthnChecks.ParseClient(clientData), Challenge, attestation);
    }

    private static uint Sign(SoftAuthenticator key, byte[] publicKey) =>
        WebAuthnChecks.CheckAssertion(Party, Challenge, Assertion(key.Get(Options()), true), publicKey);

    private static PasskeyAssertion Assertion(JsonObject credential, bool userVerification)
    {
        var response = credential["response"]!;
        byte[] Bytes(string name) => Base64Url.DecodeFromChars(response[name]!.GetValue<string>());
        return new PasskeyAssertion(
            Bytes("clientDataJSON"),
            Bytes("authenticatorData"),
            Bytes("signature"),
            userVerification
        );
    }

    private static JsonObject Options() => new() { ["challenge"] = Challenge };

    private static string Refused(Action action) => Assert.ThrowsExactly<PasskeyRefusedException>(action).Message;
}
