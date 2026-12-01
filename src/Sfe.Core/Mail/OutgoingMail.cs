namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// A message for one account: plain text always, simple HTML besides when given. No external image or address in
/// either (agents/docs/development/fully-local.md holds for mails too).
/// </summary>
/// <param name="To">The address, checked (<see cref="MailAddresses.IsAddress"/>).</param>
/// <param name="ToName">The account's name shown by mail programs, or null.</param>
/// <param name="Subject">One line.</param>
/// <param name="Text">The plain text body.</param>
/// <param name="Html">The same in HTML, or null.</param>
public sealed record OutgoingMail(string To, string? ToName, string Subject, string Text, string? Html = null);
