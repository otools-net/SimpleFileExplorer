using Otools.Net.Sfe.Core.Access.Passwords;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// A new recovery code shown in the server's console (<c>POST session/recovery</c>). Never through the logger: the
/// server's log is kept and read by administrators (AuditLogProvider).
/// </summary>
internal static class RecoveryConsole
{
    public static void Show(ResetCode code, string? address)
    {
        Console.Out.WriteLine(
            $"""

            ==============================================================
              Recovery code for the account {code.UserName}
              (asked from {address ?? "an unknown address"}):

                  {code.Code}

              Enter it on the sign-in page with a new password before
              {code.Expires:HH:mm} UTC. Not you? Ignore it.
            ==============================================================
            """
        );
        Console.Out.Flush();
    }
}
