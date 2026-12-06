using System.Security.Cryptography;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access.Passkeys;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// Checks a passkey's answer to a sign-in's challenge (with or without a password before it): the passkey is known
/// (and the account's, after a password), the authenticator sent back the account's handle (without a password), the
/// signature and everything WebAuthn checks pass, and its counter didn't go back. The passkey's counter and last use
/// are kept; every refusal is a line of the security log.
/// </summary>
internal sealed class PasskeyAssertions(HttpContext context, PasskeyStore store)
{
    private readonly ILogger _logger = context
        .RequestServices.GetRequiredService<ILoggerFactory>()
        .CreateLogger(typeof(PasskeyAssertions));

    private string? Address => context.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// The passkey that signed <paramref name="pending"/>'s challenge; null when the answer is refused (logged).
    /// </summary>
    /// <param name="pending">The challenge taken.</param>
    /// <param name="answer">The browser's answer.</param>
    /// <param name="userId">The account whose password was right; null for a sign-in without a password.</param>
    public async Task<Passkey?> CheckAsync(PendingPasskey pending, PasskeyAnswer answer, int? userId)
    {
        var cancellationToken = context.RequestAborted;
        if (await store.FindAsync(answer.Id, cancellationToken) is not { } passkey)
            return Refused(null, "the passkey is not known (removed, or of another server)");
        if (userId is { } id && passkey.UserId != id)
            return Refused(passkey, "the passkey is another account's");
        if (userId is null && !SameHandle(answer.UserHandle, passkey.UserHandle))
            return Refused(passkey, "the authenticator sent back another account's handle");
        if (answer.Assertion(userVerification: userId is null) is not { } assertion)
            return Refused(passkey, "the answer lacks the authenticator data or the signature");

        uint count;
        try
        {
            count = WebAuthnChecks.CheckAssertion(pending.Party, pending.Challenge, assertion, passkey.PublicKey);
        }
        catch (PasskeyRefusedException e)
        {
            return Refused(passkey, e.Message);
        }
        if (!CounterTaken(passkey, count))
            return null;
        await store.UsedAsync(passkey.Id, count, cancellationToken);
        return passkey;
    }

    /// <summary>WebAuthn's counter rule (<see cref="SignCounters"/>), its doubts logged.</summary>
    private bool CounterTaken(Passkey passkey, uint count)
    {
        switch (SignCounters.Check(passkey.SignCount, count))
        {
            case SignCounterCheck.WentBack:
                _logger.LogSecurityWarning(
                    "Passkey {Passkey} of account {Account} refused from {Address}: its signature counter went back "
                        + "from {Stored} to {Received}; the authenticator may have been copied",
                    passkey.Id,
                    passkey.UserId,
                    Address,
                    passkey.SignCount,
                    count
                );
                return false;
            case SignCounterCheck.BackToZero:
                _logger.LogSecurityWarning(
                    "Passkey {Passkey} of account {Account} used from {Address} with its signature counter back at 0 "
                        + "after {Stored}; taken (synced passkeys count no more)",
                    passkey.Id,
                    passkey.UserId,
                    Address,
                    passkey.SignCount
                );
                return true;
            default:
                return true;
        }
    }

    private Passkey? Refused(Passkey? passkey, string reason)
    {
        _logger.LogSecurityWarning(
            "Passkey sign-in refused for account {Account} from {Address}: {Reason}",
            passkey?.UserId,
            Address,
            reason
        );
        return null;
    }

    private static bool SameHandle(byte[]? sent, byte[] stored) =>
        sent is not null && CryptographicOperations.FixedTimeEquals(sent, stored);
}
