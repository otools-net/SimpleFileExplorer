using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// Sends one message now, with the settings in effect (<paramref name="options"/>: the server level, read at each
/// message so a change applies to the next) and the sender of their <see cref="MailTransport"/>. Requests don't call
/// it: they queue (<see cref="MailQueue"/>); the administration page's test mail does, to show the error as it is.
/// </summary>
public sealed class MailSending(Func<MailOptions> options, IEnumerable<IMailSender> senders, TimeProvider clock)
{
    private readonly IMailSender[] _senders = [.. senders];

    /// <summary>The settings in effect.</summary>
    public MailOptions Options => options();

    /// <summary>Mail is set up and can be sent: a transport is chosen and its settings are complete.</summary>
    public bool IsOn => Options is { Transport: not MailTransport.None } current && current.Problem() is null;

    /// <exception cref="MailSendException">Not sent (mail off or not set up: permanent).</exception>
    public async Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        var current = Options;
        if (current.Transport == MailTransport.None)
            throw new MailSendException("E-mail is off on this server.", permanent: true);
        if (current.Problem() is { } problem)
            throw new MailSendException(problem, permanent: true);
        var sender = Array.Find(_senders, s => s.Transport == current.Transport)
            ?? throw new MailSendException($"This server can't send e-mail by {current.Transport}.", permanent: true);
        using var message = MailMessages.Build(mail, current, clock.GetUtcNow());
        await sender.SendAsync(message, current, cancellationToken);
    }
}
