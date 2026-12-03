using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Options.Email;

/// <summary>How the connection to the SMTP server is encrypted (<see cref="MailOptions.Security"/>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MailSecurity>))]
public enum MailSecurity
{
    /// <summary>
    /// By the port: TLS from the start on 465, STARTTLS required on any other. Never plain text by itself: a server
    /// that doesn't offer STARTTLS is refused rather than sent the password in clear.
    /// </summary>
    Auto,

    /// <summary>
    /// Plain connection made encrypted by STARTTLS (port 587); refused when the server doesn't offer it.
    /// </summary>
    StartTls,

    /// <summary>TLS from the start (port 465).</summary>
    Tls,

    /// <summary>Not encrypted: only for a relay on this computer or its network (port 25).</summary>
    None,
}
