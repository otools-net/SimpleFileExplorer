using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// What a public share must be when it is made or changed (agents/docs/features/public-shares-security.md): a strong
/// enough password, a password when the space requires one, an end date within the space's longest life, a download
/// limit above zero, a short enough title. The space's settings apply when a share is made or changed, never later.
/// </summary>
public static class PublicShareRules
{
    /// <summary>The shortest password of a share.</summary>
    public const int MinPasswordLength = 8;

    /// <summary>Why a new password can't be one, or null when it can.</summary>
    public static string? PasswordError(string password) =>
        PasswordRules.Error(password, userName: null, MinPasswordLength);

    /// <summary>Why a share with these values can't be made or kept, or null when it can.</summary>
    /// <param name="share">The share as it would be saved.</param>
    /// <param name="options">The space's settings now.</param>
    /// <param name="now">The time now (UTC).</param>
    /// <param name="expiryChanged">The end date is new: it may not be in the past.</param>
    public static string? Error(PublicShare share, ShareOptions options, DateTime now, bool expiryChanged)
    {
        if (share.Label is { Length: > PublicShare.MaxLabelLength })
            return $"The title of a link can have at most {PublicShare.MaxLabelLength} characters.";
        if (share.DownloadLimit is < 1)
            return "The download limit must be at least 1. To allow any number of downloads, set no limit.";
        if (options.RequirePassword && share.PasswordHash is null)
            return "This space requires a password for every link.";
        if (share.Kind == PublicShareKind.Drop && DropError(share, options) is { } dropError)
            return dropError;
        return ExpiryError(share.Expires, options, now, expiryChanged);
    }

    /// <summary>
    /// Why a drop link's sizes can't be: a total is needed, within the space's maximum; a largest file, when set, is
    /// at least a byte and no more than the total.
    /// </summary>
    private static string? DropError(PublicShare share, ShareOptions options)
    {
        if (share.DropLimit is not { } limit || limit < 1)
            return "Say how much this link can receive in all.";
        var maximum = options.MaxDropMegabytes * Megabyte;
        if (options.MaxDropMegabytes > 0 && limit > maximum)
            return $"Links of this space can receive at most {options.MaxDropMegabytes:N0} MB in all.";
        if (share.DropFileLimit is < 1)
            return "The largest file must be at least 1 byte. To allow any size up to the total, set no limit.";
        return share.DropFileLimit > limit ? "The largest file can't be more than the total the link receives." : null;
    }

    private const long Megabyte = 1024L * 1024;

    /// <summary>Why the end date can't be one, or null when it can.</summary>
    private static string? ExpiryError(DateTime? expires, ShareOptions options, DateTime now, bool changed)
    {
        if (expires is null)
        {
            return options.MaxDays > 0
                ? $"Links of this space must end within {options.MaxDays} days: choose an end date."
                : null;
        }
        if (expires <= now)
            return changed ? "The end date must be in the future." : "The link has expired: choose a new end date.";
        return options.MaxDays > 0 && expires > now.AddDays(options.MaxDays).AddMinutes(1)
            ? $"Links of this space must end within {options.MaxDays} days."
            : null;
    }
}
