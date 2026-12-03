using Microsoft.Extensions.Logging.Abstractions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// <see cref="EmailConfirmations"/> (plan 2.3): an address waits for the code mailed to it, which works once, for its
/// account, for 15 minutes; one code a minute; dropped after too many wrong codes; nothing waits when no mail went.
/// </summary>
[TestClass]
public sealed class EmailConfirmationsTests
{
    private static readonly UserInfo Ann = Account(2, "ann");
    private static readonly UserInfo Bob = Account(3, "bob");

    private readonly SettableClock _clock = new();
    private MailOptions _options = new()
    {
        Transport = MailTransport.Smtp,
        Host = "smtp.example.com",
        FromAddress = "sfe@example.com",
    };

    [TestMethod]
    public void TheCodeMailedConfirmsTheAddressOnceForItsAccountOnly()
    {
        var (confirmations, queue) = Make();

        Assert.AreEqual(EmailBegin.Sent, confirmations.Begin(Ann, " ann@example.com "));
        var code = confirmations.PendingOf(Ann.Id)!.Code;

        Assert.AreEqual(1, queue.Waiting);
        Assert.IsNull(confirmations.Confirm(Bob.Id, code));
        Assert.AreEqual("ann@example.com", confirmations.Confirm(Ann.Id, code.ToLowerInvariant().Replace("-", " ")));
        Assert.IsNull(confirmations.Confirm(Ann.Id, code));
        Assert.IsNull(confirmations.PendingOf(Ann.Id));
    }

    [TestMethod]
    public void OneCodeAMinuteTheNewOneReplacingTheOld()
    {
        var (confirmations, queue) = Make();

        confirmations.Begin(Ann, "ann@example.com");
        var first = confirmations.PendingOf(Ann.Id)!.Code;
        var again = confirmations.Begin(Ann, "ann@example.org");
        _clock.Advance(EmailConfirmations.Resend);
        var later = confirmations.Begin(Ann, "ann@example.org");

        Assert.AreEqual((EmailBegin.TooSoon, EmailBegin.Sent), (again, later));
        Assert.AreEqual(2, queue.Waiting);
        Assert.IsNull(confirmations.Confirm(Ann.Id, first));
        Assert.AreEqual("ann@example.org", confirmations.Confirm(Ann.Id, confirmations.PendingOf(Ann.Id)?.Code));
    }

    [TestMethod]
    public void ACodeExpires()
    {
        var (confirmations, _) = Make();
        confirmations.Begin(Ann, "ann@example.com");
        var code = confirmations.PendingOf(Ann.Id)!.Code;

        _clock.Advance(EmailConfirmations.Lifetime);

        Assert.IsNull(confirmations.PendingOf(Ann.Id));
        Assert.IsNull(confirmations.Confirm(Ann.Id, code));
    }

    [TestMethod]
    public void TooManyWrongCodesDropTheAddress()
    {
        var (confirmations, _) = Make();
        confirmations.Begin(Ann, "ann@example.com");
        var code = confirmations.PendingOf(Ann.Id)!.Code;

        for (var i = 0; i < EmailConfirmations.MaxWrongCodes; i++)
            Assert.IsNull(confirmations.Confirm(Ann.Id, "AAAA-AAAA-AAAA-AAAA"));

        Assert.IsNull(confirmations.Confirm(Ann.Id, code));
    }

    [TestMethod]
    public void NothingWaitsWhenNoMailWent()
    {
        _options = new MailOptions();
        var (confirmations, queue) = Make();

        Assert.AreEqual(EmailBegin.NotSent, confirmations.Begin(Ann, "ann@example.com"));
        Assert.IsNull(confirmations.PendingOf(Ann.Id));
        Assert.AreEqual(0, queue.Waiting);
    }

    [TestMethod]
    public void TheMessageCarriesTheCodeAndTheAccount()
    {
        var pending = new PendingEmail("ann@example.com", "ABCD-EFGH-JKMN-PQRS", default, default, 0);

        var mail = AccountEmailNotices.ConfirmationCode(pending, Ann);

        Assert.AreEqual(("ann@example.com", AccountEmailNotices.CodeSubject), (mail.To, mail.Subject));
        StringAssert.Contains(mail.Text, "ABCD-EFGH-JKMN-PQRS");
        StringAssert.Contains(mail.Text, "“ann”");
    }

    private (EmailConfirmations Confirmations, MailQueue Queue) Make()
    {
        var sending = new MailSending(() => _options, [], _clock);
        var queue = new MailQueue(sending, NullLogger<MailQueue>.Instance, _clock);
        return (new EmailConfirmations(queue, _clock), queue);
    }

    private static UserInfo Account(int id, string name) =>
        new(id, name, null, UserAccount.LocalSource, UserKind.User, false, false, false, DateTime.UtcNow, null, []);

    private sealed class SettableClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
