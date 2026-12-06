using Otools.Net.Sfe.Core.Access.Passkeys;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>A challenge given to a browser, waiting for its authenticator's answer.</summary>
/// <param name="Challenge">The challenge, base64url.</param>
/// <param name="Ceremony">What it was given for.</param>
/// <param name="Party">The site it was given at.</param>
/// <param name="UserId">The account it is for (adding, second step); null for a sign-in without a name.</param>
/// <param name="Binding">
/// What ties it to the browser that asked: the session's id when adding, else the browser's <c>sfe.passkey</c> cookie.
/// </param>
/// <param name="Expires">When it stops working.</param>
/// <param name="UserHandle">Adding: the account's handle given to the authenticator, kept with the passkey.</param>
public sealed record PendingPasskey(
    string Challenge,
    PasskeyCeremony Ceremony,
    PasskeyParty Party,
    int? UserId,
    string Binding,
    DateTimeOffset Expires,
    byte[]? UserHandle = null
);
