using System.Text.Json.Serialization;
using Otools.Net.Sfe.Core.Access.Passkeys;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

// The options a browser passes to navigator.credentials.create() and .get(), and the credential it sends back, in
// the JSON forms of WebAuthn Level 3 (§5.1.8 toJSON, §5.4 and §5.5 parse…FromJSON): byte arrays as base64url.

/// <param name="Id">The RP ID: the domain passkeys belong to.</param>
/// <param name="Name">The name an authenticator may show (SFE).</param>
public sealed record PasskeyRelyingParty(string Id, string Name);

/// <param name="Id">The account's random handle, base64url (never its name nor number).</param>
/// <param name="Name">The account's name, shown by the authenticator.</param>
/// <param name="DisplayName">Its display name, or its name.</param>
public sealed record PasskeyUser(string Id, string Name, string DisplayName);

/// <param name="Type">Always <c>public-key</c>.</param>
/// <param name="Alg">A COSE algorithm: -7 (ES256) or -257 (RS256).</param>
public sealed record PasskeyAlgorithm(string Type, long Alg);

/// <param name="Type">Always <c>public-key</c>.</param>
/// <param name="Id">The credential's id, base64url.</param>
/// <param name="Transports">How the browser may reach its authenticator; null when unknown.</param>
public sealed record PasskeyDescriptor(string Type, string Id, IReadOnlyList<string>? Transports);

/// <param name="ResidentKey">Always <c>required</c>: the passkey signs in without a name typed.</param>
/// <param name="RequireResidentKey">Always true (Level 1 browsers read this one).</param>
/// <param name="UserVerification">Always <c>required</c>: a PIN, a fingerprint or a face.</param>
public sealed record PasskeySelection(string ResidentKey, bool RequireResidentKey, string UserVerification);

/// <summary>What <c>navigator.credentials.create()</c> needs to make a passkey (<c>publicKey</c>).</summary>
public sealed record PasskeyCreationOptions(
    PasskeyRelyingParty Rp,
    PasskeyUser User,
    string Challenge,
    IReadOnlyList<PasskeyAlgorithm> PubKeyCredParams,
    int Timeout,
    IReadOnlyList<PasskeyDescriptor> ExcludeCredentials,
    PasskeySelection AuthenticatorSelection,
    string Attestation
);

/// <summary>What <c>navigator.credentials.get()</c> needs to sign with a passkey (<c>publicKey</c>).</summary>
/// <param name="Challenge">The challenge, base64url (5 minutes, once).</param>
/// <param name="RpId">The domain passkeys belong to.</param>
/// <param name="Timeout">How long the browser waits, in milliseconds.</param>
/// <param name="AllowCredentials">The account's passkeys (second step); empty: any passkey of the site.</param>
/// <param name="UserVerification"><c>required</c> without a password, <c>preferred</c> after one.</param>
public sealed record PasskeyRequestOptions(
    string Challenge,
    string RpId,
    int Timeout,
    IReadOnlyList<PasskeyDescriptor> AllowCredentials,
    string UserVerification
);

/// <summary>The browser's answer: <c>PublicKeyCredential.toJSON()</c>.</summary>
/// <param name="Id">The credential's id, base64url.</param>
/// <param name="Type">Always <c>public-key</c>.</param>
/// <param name="Response">The authenticator's response.</param>
public sealed record PasskeyCredential(string? Id, string? Type, PasskeyCredentialResponse? Response);

/// <summary>An attestation response (adding) or an assertion response (signing in); byte arrays base64url.</summary>
public sealed record PasskeyCredentialResponse(
    [property: JsonPropertyName("clientDataJSON")] string? ClientDataJson,
    string? AttestationObject = null,
    string? AuthenticatorData = null,
    string? Signature = null,
    string? UserHandle = null,
    IReadOnlyList<string>? Transports = null
);

/// <summary>A sign-in with a passkey, without a name or password.</summary>
/// <param name="Credential">The browser's answer to the challenge of <c>POST session/passkey/options</c>.</param>
/// <param name="Remember">Keep the session after the browser closes.</param>
public sealed record PasskeySignIn(PasskeyCredential? Credential, bool Remember = false);

/// <param name="Ticket">The <c>secondStep</c> of the sign-in's answer.</param>
public sealed record PasskeySecondStepStart(string? Ticket);

/// <param name="Ticket">The <c>secondStep</c> of the sign-in's answer.</param>
/// <param name="Credential">The browser's answer to the challenge of <c>POST
/// session/second-step/passkey/options</c>.</param>
public sealed record PasskeySecondStep(string? Ticket, PasskeyCredential? Credential);

/// <param name="Password">The account's password, typed again.</param>
public sealed record PasskeyPassword(string? Password);

/// <param name="Name">The name to give it (empty: "Passkey").</param>
/// <param name="Credential">The browser's answer to the options of <c>POST me/passkeys/options</c>.</param>
public sealed record PasskeyAddition(string? Name, PasskeyCredential? Credential);

/// <param name="Name">The new name.</param>
public sealed record PasskeyName(string? Name);

/// <summary>The account's passkeys, and whether they can be used at this address.</summary>
/// <param name="Passkeys">Oldest first.</param>
/// <param name="Problem">Why passkeys can't be added or used here; null when they can.</param>
/// <param name="Origin">The address passkeys work at (<c>https://files.example.com</c>); null with a problem.</param>
/// <param name="Code">The account also has an authenticator app's code as its second step.</param>
public sealed record OwnPasskeys(IReadOnlyList<PasskeyInfo> Passkeys, string? Problem, string? Origin, bool Code);
