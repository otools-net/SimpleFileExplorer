using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// The messages waiting to be sent, sent one after the other by the Api's <c>MailWorker</c>
/// (<see cref="RunAsync"/>). A request only queues: it never waits for the SMTP server, so the time of its answer
/// doesn't tell whether a mail went (a password reset answers alike for every name). A message that fails is tried
/// again after <see cref="RetryDelays"/>, then given up with a line in the log. Nothing is kept on disk: the messages
/// hold codes, and those left when the server stops are lost (the log says how many).
/// </summary>
public sealed class MailQueue(MailSending sending, ILogger<MailQueue> logger, TimeProvider clock)
{
    /// <summary>Messages waiting at most: one more is refused (a flood of resets must not fill the memory).</summary>
    public const int Capacity = 100;

    private readonly Channel<OutgoingMail> _waiting = Channel.CreateBounded<OutgoingMail>(
        new BoundedChannelOptions(Capacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait }
    );

    /// <summary>
    /// The waits before the second try and the next ones; a message is tried once more than there are.
    /// </summary>
    public IReadOnlyList<TimeSpan> RetryDelays { get; set; } = [TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(1)];

    /// <summary>Messages queued and not yet taken by the worker.</summary>
    public int Waiting => _waiting.Reader.Count;

    /// <summary>
    /// Queues <paramref name="mail"/>; false when it won't be sent: mail off or not set up, the queue full, the
    /// server stopping (the last two logged).
    /// </summary>
    public bool Enqueue(OutgoingMail mail)
    {
        var options = sending.Options;
        if (options.Transport == MailTransport.None)
            return false;
        if (options.Problem() is { } problem)
        {
            logger.LogWarning("E-mail to {To} not sent: {Problem}", mail.To, problem);
            return false;
        }
        if (_waiting.Writer.TryWrite(mail))
            return true;
        logger.LogWarning(
            "E-mail to {To} not sent: {Count} messages are already waiting, or the server is stopping",
            mail.To,
            Capacity
        );
        return false;
    }

    /// <summary>Sends the messages as they come, until <paramref name="stopping"/>.</summary>
    public async Task RunAsync(CancellationToken stopping)
    {
        try
        {
            await foreach (var mail in _waiting.Reader.ReadAllAsync(stopping))
                await SendWithRetriesAsync(mail, stopping);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested) { }
        _waiting.Writer.TryComplete();
        if (Waiting > 0)
            logger.LogWarning("{Count} e-mail messages were not sent: the server stopped", Waiting);
    }

    private async Task SendWithRetriesAsync(OutgoingMail mail, CancellationToken stopping)
    {
        for (var attempt = 0; ; attempt++)
        {
            var failure = await TrySendAsync(mail, stopping);
            if (failure is null)
            {
                logger.LogInformation("E-mail sent to {To}", mail.To);
                return;
            }
            if (failure.Permanent || attempt >= RetryDelays.Count)
            {
                logger.LogError("E-mail to {To} not sent: {Reason}", mail.To, failure.Message);
                return;
            }
            var delay = RetryDelays[attempt];
            logger.LogWarning(
                "E-mail to {To} not sent yet, tried again in {Seconds} s: {Reason}",
                mail.To,
                delay.TotalSeconds,
                failure.Message
            );
            await Task.Delay(delay, clock, stopping);
        }
    }

    /// <summary>Null once sent; otherwise why not (a failure that isn't the mail's is logged with its stack).</summary>
    private async Task<MailSendException?> TrySendAsync(OutgoingMail mail, CancellationToken stopping)
    {
        try
        {
            await sending.SendAsync(mail, stopping);
            return null;
        }
        catch (MailSendException ex)
        {
            return ex;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stopping.IsCancellationRequested)
        {
            logger.LogError(ex, "Sending e-mail to {To} failed", mail.To);
            return new MailSendException("The server failed while sending it (see the log).", permanent: true, ex);
        }
    }
}
