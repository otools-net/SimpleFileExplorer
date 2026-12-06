namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// Why a sign-in with the provider ended without a session: the sign-in page tells each in a sentence of its own
/// (<c>login?sso=</c>); the details go to the log only.
/// </summary>
public enum SingleSignOnError
{
    /// <summary>The provider could not be reached or answered something unusable; or single sign-on is off.</summary>
    Failed,

    /// <summary>The provider refused, or its answer failed a check (state, token, nonce, issuer, audience).</summary>
    Refused,

    /// <summary>The sign-in waited too long, or was started in another browser.</summary>
    Expired,

    /// <summary>The person has no SFE account, and none may be created or linked.</summary>
    NoAccount,

    /// <summary>The SFE account is disabled.</summary>
    Disabled,

    /// <summary>A Local server lets only its administrators in.</summary>
    LocalAdministratorsOnly,
}
