using Otools.Net.Sfe.Core.Access.ServerSetup;

namespace Otools.Net.Sfe.Core.Access.EmailAddresses;

/// <summary>
/// An address an account gave for itself, waiting for the code mailed to it (<see cref="EmailConfirmations"/>). Kept
/// apart from the account's address until confirmed: it never receives a password reset.
/// </summary>
/// <param name="Address">The address, trimmed.</param>
/// <param name="Code">The code mailed to it (<see cref="GeneratedSetupCode"/>'s format).</param>
/// <param name="Sent">When the code was made: another one only <see cref="EmailConfirmations.Resend"/> later.</param>
/// <param name="Expires">When the code stops working.</param>
/// <param name="WrongCodes">Wrong codes typed for it so far.</param>
public sealed record PendingEmail(
    string Address,
    string Code,
    DateTimeOffset Sent,
    DateTimeOffset Expires,
    int WrongCodes
);
