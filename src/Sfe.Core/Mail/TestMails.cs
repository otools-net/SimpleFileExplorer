namespace Otools.Net.Sfe.Core.Mail;

/// <summary>The message an administrator sends from the administration page to check the e-mail settings.</summary>
public static class TestMails
{
    public const string Subject = "SFE: test message";

    public static OutgoingMail Of(string to) =>
        new(
            to,
            null,
            Subject,
            "This message was sent from SFE's administration page (System › E-mail) to check how the server sends "
                + "e-mail.\r\n\r\nIt arrived: the settings work. Nothing else needs doing.\r\n"
        );
}
