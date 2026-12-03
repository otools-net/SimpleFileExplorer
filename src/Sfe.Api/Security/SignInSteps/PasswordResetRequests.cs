using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// The asks for a reset code by e-mail (<c>POST session/password-reset</c>), worked on after the answer: the answer
/// is the same, and comes as fast, whatever the name (plan D2). The account is looked up, limited
/// (<see cref="PasswordResetLimits"/>) and mailed in the background; the security log hears of each account at most
/// once a minute and of the other names in one line a minute (<see cref="RecoveryNotices"/>'s rules), never of a code.
/// </summary>
public sealed class PasswordResetRequests(
    MailResets resets,
    PasswordResetLimits limits,
    TimeProvider clock,
    ILogger<PasswordResetRequests> logger
)
{
    private readonly RecoveryNotices _notices = new(clock);

    /// <summary>
    /// One ask at a time: two asks at once for a name would both pass its limit before either is counted.
    /// </summary>
    private readonly SemaphoreSlim _one = new(1, 1);

    /// <summary>Starts the work for <paramref name="userName"/>, asked from <paramref name="address"/>.</summary>
    public Task AskAsync(string? userName, string? address)
    {
        var name = userName?.Trim() ?? string.Empty;
        return Task.Run(async () =>
        {
            await _one.WaitAsync();
            try
            {
                await WorkAsync(name, address);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Password reset by e-mail asked for {User}: failed", name);
            }
            finally
            {
                _one.Release();
            }
        });
    }

    private async Task WorkAsync(string name, string? address)
    {
        if (name.Length > 0 && !limits.Allows(name))
        {
            if (_notices.LogRepeat(name))
            {
                logger.LogSecurityWarning(
                    "Password reset by e-mail asked for {User} from {Address}: too soon, nothing mailed",
                    name,
                    address
                );
            }

            return;
        }

        if (await resets.RequestAsync(name, CancellationToken.None))
        {
            limits.Sent(name);
            if (_notices.LogRepeat(name))
            {
                logger.LogSecurityWarning(
                    "Password reset by e-mail asked for {User} from {Address}: a code was mailed",
                    name,
                    address
                );
            }
        }
        else if (_notices.LogOther() is { } leftOut)
        {
            logger.LogSecurityWarning(
                "Password reset by e-mail asked for {User} from {Address}: no reset by e-mail for this name, nothing "
                    + "mailed ({LeftOut} more such asks left out of the log since the last one)",
                name,
                address,
                leftOut
            );
        }
    }
}
