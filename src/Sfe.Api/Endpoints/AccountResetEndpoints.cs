using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints;

/// <summary>What an administrator asks for an account's reset: a mail to its address, or a code to hand over.</summary>
public sealed record AccountResetInput(bool ByMail);

/// <summary>
/// The answer: <paramref name="Sent"/> when mailed; else the code made, shown once, and when it stops working.
/// </summary>
public sealed record AccountResetMade(bool Sent, string? Code = null, DateTime? Expires = null);

/// <summary>
/// Resets by an administrator (plan 4.2): <c>POST access/users/{id}/password-reset</c> mails the account a reset code
/// (its confirmed address, whatever <c>Sfe:Mail:ResetFor</c> says), or makes a code that the administrator hands over
/// (24 hours). Either way the account chooses its own password on the sign-in page: the administrator never learns
/// it. The rule of passwords (<see cref="AccountReach"/>); session-only; a security line.
/// </summary>
public static class AccountResetEndpoints
{
    public static RouteGroupBuilder MapAccountResetEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/access/users/{id:int}/password-reset", ResetAsync)
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers)
            .SessionOnly()
            .WithTags("Access")
            .WithName("ResetAccountPassword")
            .WithSummary("Mails an account a reset code, or makes one to hand over: the account chooses its password.")
            .WithDescription(
                "`byMail`: a code mailed to the account's confirmed address (409 when it has none or mail is off). "
                    + "Otherwise a code is answered, shown once, that works for 24 hours on the sign-in page "
                    + "(Have a code from an administrator?). Both stop working if the password changes."
            );
        return api;
    }

    private static async Task<Results<Ok<AccountResetMade>, NotFound, ForbidHttpResult, ProblemHttpResult>> ResetAsync(
        HttpContext context,
        MailResets resets,
        AccessService accounts,
        int id,
        AccountResetInput input,
        CancellationToken cancellationToken
    )
    {
        var current = context.RequestServices.GetRequiredService<CurrentAccess>();
        if (await AccountReach.CheckAsync(accounts, current, id, cancellationToken) is { } refused)
            return refused is NotFound notFound ? notFound : (ForbidHttpResult)refused;
        var actor = (await current.GetAsync()).User?.UserName;
        var logger = context
            .RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(AccountResetEndpoints));

        if (input.ByMail)
        {
            if (!await resets.SendForAsync(id, cancellationToken))
                return Problem("This account has no confirmed e-mail address, or the server can't send e-mail now.");
            logger.LogSecurityWarning(
                "Password reset: a code mailed to account {Account}, asked by {Actor}",
                id,
                actor
            );
            return TypedResults.Ok(new AccountResetMade(true));
        }

        if (await resets.HandOverAsync(id, cancellationToken) is not { } code)
            return Problem("Only an enabled account whose password SFE keeps can get a reset code.");
        logger.LogSecurityWarning("Password reset: a code made for account {Account} by {Actor}", id, actor);
        return TypedResults.Ok(new AccountResetMade(false, code.Code, code.Expires));
    }

    private static ProblemHttpResult Problem(string message) =>
        TypedResults.Problem(message, statusCode: StatusCodes.Status409Conflict);
}
