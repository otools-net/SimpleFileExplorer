using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Options.Email;

/// <summary>
/// Which accounts may reset a forgotten password with a code mailed to their address
/// (<see cref="MailOptions.ResetFor"/>). Only local accounts, enabled, with a confirmed address, ever do (plan D5).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<MailResetFor>))]
public enum MailResetFor
{
    /// <summary>No account: the sign-in page offers the console recovery only.</summary>
    Nobody,

    /// <summary>Every account but the server administrators (who recover on the server's console).</summary>
    Users,

    /// <summary>Every account, server administrators too.</summary>
    Everyone,
}
