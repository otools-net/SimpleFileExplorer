using System.Buffers.Text;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Passkeys;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>The options of passkey ceremonies, as the browser takes them.</summary>
internal static class PasskeyOptions
{
    private const string PublicKey = "public-key";

    /// <summary>The name authenticators show for the site.</summary>
    public const string SiteName = "SFE";

    /// <summary>The browser waits as long as the challenge works.</summary>
    private static int Timeout => (int)PendingPasskeys.Lifetime.TotalMilliseconds;

    /// <summary>To make a passkey for <paramref name="user"/>; its passkeys already made are excluded.</summary>
    public static PasskeyCreationOptions Creation(
        PendingPasskey pending,
        SessionUser user,
        byte[] userHandle,
        IReadOnlyList<(byte[] Id, string? Transports)> existing
    ) =>
        new(
            new PasskeyRelyingParty(pending.Party.RpId, SiteName),
            new PasskeyUser(
                Base64Url.EncodeToString(userHandle),
                user.UserName,
                string.IsNullOrWhiteSpace(user.DisplayName) ? user.UserName : user.DisplayName
            ),
            pending.Challenge,
            [.. CoseKey.Algorithms.Select(alg => new PasskeyAlgorithm(PublicKey, alg))],
            Timeout,
            Descriptors(existing),
            new PasskeySelection("required", true, "required"),
            "none"
        );

    /// <summary>
    /// To sign with a passkey: any of the site's (<paramref name="allowed"/> empty) with its user verified, or one of
    /// the account's after its password.
    /// </summary>
    public static PasskeyRequestOptions Request(
        PendingPasskey pending,
        IReadOnlyList<(byte[] Id, string? Transports)> allowed
    ) =>
        new(
            pending.Challenge,
            pending.Party.RpId,
            Timeout,
            Descriptors(allowed),
            pending.Ceremony == PasskeyCeremony.SignIn ? "required" : "preferred"
        );

    private static List<PasskeyDescriptor> Descriptors(IReadOnlyList<(byte[] Id, string? Transports)> credentials) =>
        [
            .. credentials.Select(c => new PasskeyDescriptor(
                PublicKey,
                Base64Url.EncodeToString(c.Id),
                c.Transports?.Split(',', StringSplitOptions.RemoveEmptyEntries)
            )),
        ];
}
