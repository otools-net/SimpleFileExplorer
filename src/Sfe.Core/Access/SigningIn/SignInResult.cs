namespace Otools.Net.Sfe.Core.Access.SigningIn;

/// <summary>How a sign-in ended.</summary>
/// <param name="Status">Signed in, or why not.</param>
/// <param name="User">The account, when signed in.</param>
/// <param name="LockedUntil">When a locked account may try again.</param>
public sealed record SignInResult(SignInStatus Status, SessionUser? User = null, DateTime? LockedUntil = null);
