using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>
/// How the server sends e-mail now (the settings themselves are <c>mail.*</c> of <c>api/settings</c>).
/// </summary>
/// <param name="Transport">How mail is sent: `none` (off), `smtp`, `folder`.</param>
/// <param name="Problem">Why no mail can be sent with the settings saved, in a sentence; null when it can, or
/// off.</param>
/// <param name="Password">
/// Where the SMTP password comes from: `none`, `page` (typed on the administration page, kept protected) or
/// `configuration` (`Sfe:Mail:Password`, which wins). Never the password itself.
/// </param>
/// <param name="Folder">Where the `folder` transport writes its messages, on the server's disk; null otherwise.</param>
public sealed record MailStatusView(MailTransport Transport, string? Problem, string Password, string? Folder)
{
    /// <summary>No password set.</summary>
    public const string NoPassword = "none";

    /// <summary>The password was typed on the page.</summary>
    public const string PasswordOnPage = "page";

    /// <summary>The password is in the server's configuration.</summary>
    public const string PasswordInConfiguration = "configuration";
}

/// <param name="Password">The SMTP account's password (or app password), as the provider gives it.</param>
public sealed record MailPasswordInput(string? Password);

/// <param name="To">The address the test message goes to.</param>
public sealed record MailTestInput(string? To);

/// <summary>What became of a test message.</summary>
/// <param name="Sent">The SMTP server took it (or the file was written): delivery is then up to the mail
/// servers.</param>
/// <param name="Error">Why not, as the SMTP server said it; null when sent.</param>
public sealed record MailTestView(bool Sent, string? Error);
