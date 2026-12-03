using Otools.Net.Sfe.Core.Access.ServerSetup;

namespace Otools.Net.Sfe.Core.Access.Passwords;

/// <summary>A one-time code that sets an account's password (<see cref="ResetCodes"/>).</summary>
/// <param name="Kind">What made it, and so who may see it.</param>
/// <param name="UserId">The account's id.</param>
/// <param name="UserName">The account the code is for.</param>
/// <param name="Code">The code (<see cref="GeneratedSetupCode"/>'s format). A console recovery's is shown only where
/// the server runs (its console and <see cref="AccountRecovery.FilePath"/>), never to the browser.</param>
/// <param name="Expires">When it stops working (UTC).</param>
/// <param name="Stamp">The account's security stamp when the code was made: a code tied to it stops working once the
/// stamp changes (a new password meanwhile); null for a code not tied to it.</param>
public sealed record ResetCode(
    ResetKind Kind,
    int UserId,
    string UserName,
    string Code,
    DateTime Expires,
    string? Stamp = null
);
