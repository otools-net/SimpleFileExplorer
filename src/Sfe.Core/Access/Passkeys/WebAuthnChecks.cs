using System.Security.Cryptography;
using System.Text;

namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>
/// The checks of WebAuthn's two ceremonies (W3C WebAuthn Level 3, §7.1 registering a new credential and §7.2 verifying
/// an assertion), on what the browser sent back. Attestation is not used: SFE asks for <c>none</c> and trusts no
/// authenticator's maker, so a statement some authenticator sends anyway is ignored, and the public key is the one in
/// the authenticator data. Each check that fails throws <see cref="PasskeyRefusedException"/> with the reason for
/// the log.
/// </summary>
public static class WebAuthnChecks
{
    /// <summary>
    /// The passkey made by a registration (§7.1): the browser's <paramref name="client"/> data answered
    /// <paramref name="challenge"/> at <paramref name="party"/>, and the authenticator verified its user.
    /// </summary>
    public static NewPasskey CheckRegistration(
        PasskeyParty party,
        ClientData client,
        string challenge,
        byte[] attestationObject
    )
    {
        CheckClient(party, client, challenge, ClientData.Create);
        var authenticator = ReadAttestation(attestationObject);
        CheckAuthenticator(party, authenticator, userVerification: true);
        if (authenticator.CredentialId is not { } id || authenticator.PublicKey is not { } publicKey)
            throw new PasskeyRefusedException("the authenticator sent no credential");
        try
        {
            CoseKey.Parse(CborDecoder.DecodeWhole(publicKey));
        }
        catch (FormatException e)
        {
            throw new PasskeyRefusedException(e.Message);
        }
        return new NewPasskey(id, publicKey, authenticator.SignCount, authenticator.Aaguid);
    }

    /// <summary>
    /// The signature counter of an assertion (§7.2) by the passkey whose public key is <paramref name="publicKey"/>:
    /// the browser's data answered <paramref name="challenge"/> at <paramref name="party"/>, the authenticator signed
    /// it, and verified its user when the assertion asks for it.
    /// </summary>
    public static uint CheckAssertion(
        PasskeyParty party,
        string challenge,
        PasskeyAssertion assertion,
        byte[] publicKey
    )
    {
        var client = ParseClient(assertion.ClientDataJson);
        CheckClient(party, client, challenge, ClientData.Get);
        var authenticator = Parse(assertion.AuthenticatorData);
        CheckAuthenticator(party, authenticator, assertion.UserVerification);
        var signed = assertion.AuthenticatorData.Concat(SHA256.HashData(assertion.ClientDataJson)).ToArray();
        CoseKey key;
        try
        {
            key = CoseKey.FromBytes(publicKey);
        }
        catch (FormatException e)
        {
            throw new PasskeyRefusedException("the passkey's stored key is unreadable: " + e.Message);
        }
        if (!key.Verify(signed, assertion.Signature))
            throw new PasskeyRefusedException("the signature is wrong");
        return authenticator.SignCount;
    }

    /// <summary>The browser's client data; refused when it isn't one.</summary>
    public static ClientData ParseClient(byte[] json)
    {
        try
        {
            return ClientData.Parse(json);
        }
        catch (FormatException e)
        {
            throw new PasskeyRefusedException(e.Message);
        }
    }

    private static void CheckClient(PasskeyParty party, ClientData client, string challenge, string type)
    {
        if (client.Type != type)
            throw new PasskeyRefusedException($"the ceremony is {client.Type}, not {type}");
        if (!string.Equals(client.Challenge, challenge, StringComparison.Ordinal))
            throw new PasskeyRefusedException("the challenge is not the server's");
        if (!string.Equals(client.Origin, party.Origin, StringComparison.Ordinal))
            throw new PasskeyRefusedException($"the page's origin {Cut(client.Origin)} is not {party.Origin}");
        if (client.CrossOrigin)
            throw new PasskeyRefusedException("the page was in a frame of another site");
    }

    private static void CheckAuthenticator(PasskeyParty party, AuthenticatorData data, bool userVerification)
    {
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(party.RpId));
        if (!CryptographicOperations.FixedTimeEquals(data.RpIdHash, expected))
            throw new PasskeyRefusedException($"the authenticator signed for another site than {party.RpId}");
        if (!data.UserPresent)
            throw new PasskeyRefusedException("nobody was present at the authenticator");
        if (userVerification && !data.UserVerified)
            throw new PasskeyRefusedException("the authenticator did not verify its user");
        if (!data.FlagsConsistent)
            throw new PasskeyRefusedException("the authenticator's flags contradict each other");
    }

    private static AuthenticatorData ReadAttestation(byte[] attestationObject)
    {
        object? cbor;
        try
        {
            cbor = CborDecoder.DecodeWhole(attestationObject);
        }
        catch (FormatException e)
        {
            throw new PasskeyRefusedException(e.Message);
        }
        if (
            cbor is not Dictionary<object, object?> map
            || map.GetValueOrDefault("fmt") is not string
            || map.GetValueOrDefault("attStmt") is not Dictionary<object, object?>
            || map.GetValueOrDefault("authData") is not byte[] authData
        )
        {
            throw new PasskeyRefusedException("the attestation object lacks fmt, attStmt or authData");
        }
        return Parse(authData);
    }

    private static AuthenticatorData Parse(byte[] bytes)
    {
        try
        {
            return AuthenticatorData.Parse(bytes);
        }
        catch (FormatException e)
        {
            throw new PasskeyRefusedException(e.Message);
        }
    }

    /// <summary>A text from the browser, short and without control characters, for the log.</summary>
    private static string Cut(string text) => new([.. text.Where(c => !char.IsControl(c)).Take(100)]);
}
