namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>What an administrator asks for an account's reset: a mail to its address, or a code to hand over.</summary>
public sealed record AccountResetInput(bool ByMail);

/// <summary>
/// The answer: <paramref name="Sent"/> when mailed; else the code made, shown once, and when it stops working.
/// </summary>
public sealed record AccountResetMade(bool Sent, string? Code = null, DateTime? Expires = null);
