using Otools.Net.Sfe.Api.Security.ProtectedSecrets;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// A guest opening a public share with the token of its link (agents/docs/features/public-shares-security.md). Wrong
/// tokens count against the address as wrong access tokens do (<see cref="SignInThrottle"/>, an IPv6 visitor by its
/// /64): per token tried, and the address as a whole once per different token. Wrong passwords count per address and
/// share, never locking the share for its other guests; at most <see cref="PasswordChecksAtOnce"/> passwords are
/// checked at once on the whole server (each costs 210 000 rounds of hashing). The log names a share by its lookup
/// part or its id, never by its secret nor its password.
/// </summary>
internal sealed class SharedOpening(
    PublicShareGuests guests,
    SharedGate gate,
    SignInThrottle throttle,
    SharePasses passes,
    ILogger<SharedOpening> logger
)
{
    /// <summary>Passwords of shares checked at once on the server; the next ones wait their turn.</summary>
    public const int PasswordChecksAtOnce = 2;

    /// <summary>
    /// The name an address's wrong share tokens are counted under (no account name holds this character).
    /// </summary>
    internal const string TokenThrottleName = "\u0001share-token";

    /// <summary>How many times the sign-ins' limit of different wrong tokens blocks the whole address.</summary>
    private const int DifferentTokens = 4;

    private static readonly SemaphoreSlim PasswordChecks = new(PasswordChecksAtOnce, PasswordChecksAtOnce);

    /// <summary>How an attempt to open a share ended.</summary>
    internal enum Outcome
    {
        /// <summary>Opened: the pass is given.</summary>
        Opened,

        /// <summary>No share answers this token (unknown, wrong, ended, expired, paused).</summary>
        Gone,

        /// <summary>The share needs its password, and none came.</summary>
        NeedsPassword,

        /// <summary>The password is wrong.</summary>
        WrongPassword,

        /// <summary>This address tried too many wrong tokens or passwords, and waits.</summary>
        Throttled,
    }

    /// <summary>Opens the share of <paramref name="input"/>'s token; gives the pass when it opens.</summary>
    public async Task<(Outcome Outcome, SharedScope? Scope)> OpenAsync(HttpContext context, SharedOpenInput input)
    {
        var address = AddressKeys.Of(context);
        var parsed = PublicShareToken.TryParse(input.Token, out var lookup, out var hash);
        var lookupName = LookupThrottleName(parsed ? lookup : null);
        if (
            throttle.LockedUntil(TokenThrottleName, address) is not null
            || throttle.LockedUntil(lookupName, address) is not null
        )
        {
            return Throttled(context, parsed ? lookup : null);
        }

        var share = parsed ? await guests.FindByTokenAsync(lookup, hash, context.RequestAborted) : null;
        if (share is null)
        {
            WrongToken(context, parsed ? lookup : null, address);
            return (Outcome.Gone, null);
        }
        throttle.Succeeded(lookupName, address);
        if (await gate.ScopeAsync(share, context.RequestAborted) is not { } scope)
            return (Outcome.Gone, null);

        var passwordOutcome = await CheckPasswordAsync(context, share, input.Password, address);
        if (passwordOutcome == Outcome.Throttled)
            return Throttled(context, $"share #{share.Id}");
        if (passwordOutcome is { } refused)
            return (refused, null);

        passes.Give(context, share.Id, share.PassStamp);
        await guests.CountOpenAsync(share.Id, context.RequestAborted);
        return (Outcome.Opened, scope);
    }

    /// <summary>The share's password checked; null when it is right or the share has none.</summary>
    private async Task<Outcome?> CheckPasswordAsync(
        HttpContext context,
        GuestShare share,
        string? password,
        string address
    )
    {
        if (share.PasswordHash is null)
            return null;
        if (string.IsNullOrEmpty(password))
            return Outcome.NeedsPassword;
        var name = PasswordThrottleName(share.Id);
        if (throttle.LockedUntil(name, address) is not null)
            return Outcome.Throttled;

        bool right;
        await PasswordChecks.WaitAsync(context.RequestAborted);
        try
        {
            right = PasswordHashing.Verify(password, share.PasswordHash, out _);
        }
        finally
        {
            PasswordChecks.Release();
        }

        if (right)
        {
            throttle.Succeeded(name, address);
            return null;
        }
        var until = throttle.Failed(name, address);
        logger.LogSecurityWarning(
            "Public shares: wrong password for share #{Id} from {Address}{Locked}",
            share.Id,
            context.Connection.RemoteIpAddress?.ToString(),
            until is { } locked ? $"; that address now waits until {locked:u}" : string.Empty
        );
        return Outcome.WrongPassword;
    }

    /// <summary>
    /// Counts a wrong token against its lookup part from this address and, the first time that part fails, against
    /// the address as a whole (so that a few mistyped links don't refuse every share to a shared address).
    /// </summary>
    private void WrongToken(HttpContext context, string? lookup, string address)
    {
        var name = LookupThrottleName(lookup);
        var newPart = !throttle.IsCounting(name, address);
        var partLocked = throttle.Failed(name, address);
        var addressLocked = newPart ? throttle.Failed(TokenThrottleName, address, DifferentTokens) : null;
        var until = addressLocked ?? partLocked;
        logger.LogSecurityWarning(
            "Public shares: link {Lookup} refused from {Address}: unknown, wrong, ended or expired{Locked}",
            lookup ?? "(not a share's link)",
            context.Connection.RemoteIpAddress?.ToString(),
            until is { } locked ? $"; that address now waits until {locked:u}" : string.Empty
        );
    }

    /// <summary>An opening refused because the address waits after too many wrong tries; logged.</summary>
    private (Outcome, SharedScope?) Throttled(HttpContext context, string? what)
    {
        logger.LogSecurityWarning(
            "Public shares: opening {What} refused from {Address}: that address tried too many wrong links or "
                + "passwords and waits",
            what ?? "a link",
            context.Connection.RemoteIpAddress?.ToString()
        );
        return (Outcome.Throttled, null);
    }

    /// <summary>The name one lookup part's wrong tokens are counted under, beside the address.</summary>
    internal static string LookupThrottleName(string? lookup) => TokenThrottleName + ":" + (lookup ?? "");

    /// <summary>The name one share's wrong passwords are counted under, beside the address.</summary>
    internal static string PasswordThrottleName(long id) => "\u0001share-password:" + id;
}
