using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using MimeKit;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Mailing;

/// <summary>
/// <see cref="MailQueue"/>: messages sent one after the other, tried again when it may help, refused when mail is off
/// or the queue full, and what is left told when the server stops.
/// </summary>
[TestClass]
public sealed class MailQueueTests
{
    private static readonly MailOptions SmtpOptions = new()
    {
        Transport = MailTransport.Smtp,
        Host = "smtp.example.com",
        FromAddress = "sfe@example.com",
    };

    private readonly WarningLog _log = new();
    private CancellationTokenSource _stop = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Initialize() => _stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);

    [TestCleanup]
    public void Cleanup()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    [TestMethod]
    public async Task TheMessagesQueuedAreSentInOrder()
    {
        var sender = new FakeSender();
        var queue = Queue(sender);
        var running = queue.RunAsync(_stop.Token);

        foreach (var subject in new[] { "one", "two", "three" })
            Assert.IsTrue(queue.Enqueue(Mail(subject)));

        await WaitForAsync(() => sender.Sent.Count == 3);
        CollectionAssert.AreEqual(new[] { "one", "two", "three" }, sender.Sent.ToArray());
        await StopAsync(running);
    }

    [TestMethod]
    public async Task AFailureThatMayPassIsTriedAgain()
    {
        var sender = new FakeSender(Transient(), Transient());
        var queue = Queue(sender);
        var running = queue.RunAsync(_stop.Token);

        queue.Enqueue(Mail("reset"));

        await WaitForAsync(() => sender.Sent.Count == 1);
        Assert.AreEqual(3, sender.Calls);
        Assert.AreEqual(2, _log.Entries.Count(e => e.Contains("tried again")), _log.ToString());
        Assert.IsFalse(_log.Entries.Any(e => e.StartsWith("Error", StringComparison.Ordinal)), _log.ToString());
        await StopAsync(running);
    }

    [TestMethod]
    public async Task AfterTheRetriesItGivesUpAndGoesOn()
    {
        var sender = new FakeSender(Transient(), Transient(), Transient());
        var queue = Queue(sender);
        var running = queue.RunAsync(_stop.Token);

        queue.Enqueue(Mail("lost"));
        queue.Enqueue(Mail("next"));

        await WaitForAsync(() => sender.Sent.Count == 1);
        Assert.AreEqual(4, sender.Calls);
        CollectionAssert.AreEqual(new[] { "next" }, sender.Sent.ToArray());
        Assert.AreEqual(1, _log.Entries.Count(e => e.StartsWith("Error", StringComparison.Ordinal)), _log.ToString());
        await StopAsync(running);
    }

    [TestMethod]
    public async Task APermanentFailureIsNotTriedAgain()
    {
        var sender = new FakeSender(new MailSendException("550 No such user", permanent: true));
        var queue = Queue(sender);
        var running = queue.RunAsync(_stop.Token);

        queue.Enqueue(Mail("refused"));
        queue.Enqueue(Mail("next"));

        await WaitForAsync(() => sender.Sent.Count == 1);
        Assert.AreEqual(2, sender.Calls);
        Assert.IsTrue(_log.Entries.Any(e => e.Contains("550 No such user")), _log.ToString());
        await StopAsync(running);
    }

    [TestMethod]
    public async Task AFailureOfTheServerItselfIsLoggedAndTheQueueGoesOn()
    {
        var sender = new FakeSender(new InvalidOperationException("a bug"));
        var queue = Queue(sender);
        var running = queue.RunAsync(_stop.Token);

        queue.Enqueue(Mail("broken"));
        queue.Enqueue(Mail("next"));

        await WaitForAsync(() => sender.Sent.Count == 1);
        Assert.AreEqual(2, sender.Calls);
        Assert.IsTrue(_log.Entries.Any(e => e.Contains("a bug")), _log.ToString());
        await StopAsync(running);
    }

    [TestMethod]
    public void NothingIsQueuedWhileMailIsOffOrIncomplete()
    {
        var off = Queue(new FakeSender(), new MailOptions());
        var incomplete = Queue(new FakeSender(), new MailOptions { Transport = MailTransport.Smtp });

        Assert.IsFalse(off.Enqueue(Mail("off")));
        Assert.IsEmpty(_log.Entries, "mail off is not a warning");
        Assert.IsFalse(incomplete.Enqueue(Mail("incomplete")));
        Assert.AreEqual(0, off.Waiting + incomplete.Waiting);
        Assert.Contains("No sender address", _log.Entries.Single(), _log.ToString());
    }

    [TestMethod]
    public void AFullQueueRefusesMore()
    {
        var queue = Queue(new FakeSender());

        for (var i = 0; i < MailQueue.Capacity; i++)
            Assert.IsTrue(queue.Enqueue(Mail($"mail {i}")), $"mail {i}");

        Assert.IsFalse(queue.Enqueue(Mail("one too many")));
        Assert.AreEqual(MailQueue.Capacity, queue.Waiting);
        Assert.Contains("already waiting", _log.Entries.Single(), _log.ToString());
    }

    [TestMethod]
    public async Task StoppingTellsWhatIsLeftAndRefusesMore()
    {
        var sender = new FakeSender();
        var queue = Queue(sender);
        queue.Enqueue(Mail("left 1"));
        queue.Enqueue(Mail("left 2"));
        await _stop.CancelAsync();

        await queue.RunAsync(_stop.Token);

        Assert.AreEqual(0, sender.Calls);
        Assert.IsTrue(_log.Entries.Any(e => e.Contains("2 e-mail messages were not sent")), _log.ToString());
        Assert.IsFalse(queue.Enqueue(Mail("too late")));
    }

    private MailQueue Queue(FakeSender sender, MailOptions? options = null)
    {
        var logger = LoggerFactory.Create(_log.AddTo).CreateLogger<MailQueue>();
        var sending = new MailSending(() => options ?? SmtpOptions, [sender], TimeProvider.System);
        return new MailQueue(sending, logger, TimeProvider.System) { RetryDelays = [TimeSpan.Zero, TimeSpan.Zero] };
    }

    private async Task StopAsync(Task running)
    {
        await _stop.CancelAsync();
        await running;
    }

    private async Task WaitForAsync(Func<bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (!done() && DateTime.UtcNow < until)
            await Task.Delay(10, TestContext.CancellationToken);
        Assert.IsTrue(done(), _log.ToString());
    }

    private static MailSendException Transient() => new("421 Try later", permanent: false);

    private static OutgoingMail Mail(string subject) => new("ann@example.com", null, subject, "Text");

    /// <summary>Fails with the exceptions given, one per call in order, then sends (keeps the subject).</summary>
    private sealed class FakeSender(params Exception[] failures) : IMailSender
    {
        private int _calls;

        public MailTransport Transport => MailTransport.Smtp;

        public int Calls => Volatile.Read(ref _calls);

        public ConcurrentQueue<string> Sent { get; } = new();

        public Task SendAsync(MimeMessage message, MailOptions options, CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _calls) - 1;
            if (call < failures.Length)
                throw failures[call];
            Sent.Enqueue(message.Subject ?? "");
            return Task.CompletedTask;
        }
    }
}
