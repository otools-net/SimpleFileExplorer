using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>What the routes of <see cref="MailEndpoints"/> use (bound with <c>[AsParameters]</c>).</summary>
internal sealed record MailServices(
    MailSending Sending,
    MailPassword Password,
    FolderMailSender Folder,
    CurrentAccess Current,
    ILoggerFactory Loggers
);
