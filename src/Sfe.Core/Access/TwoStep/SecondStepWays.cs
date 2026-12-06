using Otools.Net.Sfe.Core.Access.Passkeys;

namespace Otools.Net.Sfe.Core.Access.TwoStep;

/// <summary>
/// The ways an account answers the second step after its password: the code of an authenticator app
/// (<see cref="SecondSteps"/>), or one of its passkeys (<see cref="PasskeyStore"/>). Either one turns the second step
/// on; both are removed when an administrator or the console's recovery resets it.
/// </summary>
public sealed class SecondStepWays(SecondSteps codes, PasskeyStore passkeys)
{
    /// <summary>Which ways the account has (from memory once asked).</summary>
    public async Task<SecondStepKinds> OfAsync(int userId, CancellationToken cancellationToken) =>
        new(await codes.IsOnAsync(userId, cancellationToken), await passkeys.HasAnyAsync(userId, cancellationToken));

    /// <summary>Whether a password alone doesn't sign the account in.</summary>
    public async Task<bool> IsOnAsync(int userId, CancellationToken cancellationToken) =>
        (await OfAsync(userId, cancellationToken)).Any;

    /// <summary>Removes both (a lost phone, a lost key); whether there was any.</summary>
    public async Task<bool> ResetAsync(int userId, CancellationToken cancellationToken)
    {
        var code = await codes.TurnOffAsync(userId, cancellationToken);
        return await passkeys.RemoveAllAsync(userId, cancellationToken) > 0 || code;
    }
}
