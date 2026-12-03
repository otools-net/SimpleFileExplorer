using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>
/// E-mail on this server, for its administrators (Administration › System › E-mail): where it stands, the SMTP
/// password (write-only), and a test message sent at once so that the SMTP server's answer is seen as it is. The
/// settings are ordinary server settings (<c>mail.*</c>), saved through <c>PATCH api/settings</c>
/// (agents/docs/features/mail.md).
/// </summary>
public static class MailEndpoints
{
    /// <summary>Maps the mail routes (<c>/mail</c>…).</summary>
    public static RouteGroupBuilder MapMailEndpoints(this RouteGroupBuilder api)
    {
        var mail = api.MapGroup("/mail").WithTags("Mail");

        mail.MapGet("/", Status)
            .RequireRight(Rights.ServerSettings)
            .WithName("GetMailStatus")
            .WithSummary(
                "How the server sends e-mail: the transport, what is missing for mail to go, and where the SMTP "
                    + "password comes from (never the password itself)."
            );

        mail.MapPut("/password", SetPasswordAsync)
            .RequireRight(Rights.ServerSettings)
            .SessionOnly()
            .WithName("SetMailPassword")
            .WithSummary(
                "Sets the SMTP password; kept protected in a file readable by the server only, never sent back. A "
                    + "password in the configuration (Sfe:Mail:Password) wins over it."
            );

        mail.MapDelete("/password", RemovePasswordAsync)
            .RequireRight(Rights.ServerSettings)
            .SessionOnly()
            .WithName("RemoveMailPassword")
            .WithSummary("Removes the SMTP password typed on the administration page.");

        mail.MapPost("/test", TestAsync)
            .RequireRight(Rights.ServerSettings)
            .RequireRateLimiting(RequestLimits.TestMail)
            .WithName("SendTestMail")
            .WithSummary(
                "Sends a test message now with the settings saved, waiting for the SMTP server: `sent`, or the error "
                    + "as the server gave it. 5 a minute per caller."
            );

        return api;
    }

    private static Ok<MailStatusView> Status([AsParameters] MailServices services)
    {
        var options = services.Sending.Options;
        var password =
            !string.IsNullOrEmpty(options.Password) ? MailStatusView.PasswordInConfiguration
            : services.Password.Get() is not null ? MailStatusView.PasswordOnPage
            : MailStatusView.NoPassword;
        var folder = options.Transport == MailTransport.Folder ? services.Folder.FolderOf(options) : null;
        return TypedResults.Ok(new MailStatusView(options.Transport, options.Problem(), password, folder));
    }

    private static async Task<Results<NoContent, ValidationProblem>> SetPasswordAsync(
        MailPasswordInput input,
        [AsParameters] MailServices services
    )
    {
        var password = input.Password ?? string.Empty;
        if (password.Length is 0 or > MailPassword.MaxLength || password.Any(char.IsControl))
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["password"] =
                    [
                        $"The password as the provider gives it, at most {MailPassword.MaxLength} characters.",
                    ],
                }
            );
        }

        services.Password.Set(password);
        await LogAsync(services, "SMTP password set by {User}");
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> RemovePasswordAsync([AsParameters] MailServices services)
    {
        services.Password.Remove();
        await LogAsync(services, "SMTP password removed by {User}");
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<MailTestView>, ValidationProblem>> TestAsync(
        MailTestInput input,
        [AsParameters] MailServices services,
        CancellationToken cancellationToken
    )
    {
        if (!MailAddresses.IsAddress(input.To))
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["to"] = ["One e-mail address (ann@example.com)."] }
            );
        }

        var to = input.To!.Trim();
        var user = (await services.Current.GetAsync()).User?.UserName;
        Logger(services).LogSecurityWarning("Test e-mail to {To} asked by {User}", to, user);
        try
        {
            await services.Sending.SendAsync(TestMails.Of(to), cancellationToken);
            return TypedResults.Ok(new MailTestView(true, null));
        }
        catch (MailSendException ex)
        {
            return TypedResults.Ok(new MailTestView(false, ex.Message));
        }
    }

    /// <summary>
    /// A security line: who changed how the server sends mail (<paramref name="message"/> names {User}).
    /// </summary>
    private static async Task LogAsync(MailServices services, string message)
    {
        var state = await services.Current.GetAsync();
        Logger(services).LogSecurityWarning(message, state.User?.UserName);
    }

    private static ILogger Logger(MailServices services) => services.Loggers.CreateLogger(typeof(MailEndpoints));
}
