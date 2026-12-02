using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Options.Email;

/// <summary>How the server sends e-mail (<see cref="MailOptions.Transport"/>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MailTransport>))]
public enum MailTransport
{
    /// <summary>No mail is sent: the features needing it are offered without it (the console recovery).</summary>
    None,

    /// <summary>Through an SMTP server (a provider's, the home router's, a relay).</summary>
    Smtp,

    /// <summary>
    /// Each message written as an <c>.eml</c> file to <see cref="MailOptions.Folder"/>: for tests, and for installs
    /// relaying mail by other means.
    /// </summary>
    Folder,
}
