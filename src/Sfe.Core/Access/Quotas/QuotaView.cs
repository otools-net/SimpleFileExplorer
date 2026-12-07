namespace Otools.Net.Sfe.Core.Access.Quotas;

/// <summary>An account's storage in a space, as administrators and the account see it.</summary>
/// <param name="UserId">The account.</param>
/// <param name="UserName">Its sign-in name.</param>
/// <param name="DisplayName">Its display name, if any.</param>
/// <param name="Home">Its home folder (root-relative); null when it has none, and then nothing is counted.</param>
/// <param name="UsedBytes">What the home folder holds; null before its first count.</param>
/// <param name="LimitBytes">The limit that applies; null when none does.</param>
/// <param name="OwnLimitMegabytes">Its own limit: null follows the space's default, 0 is none.</param>
/// <param name="CountedAt">When the home folder was last counted from the index.</param>
public sealed record QuotaView(
    int UserId,
    string UserName,
    string? DisplayName,
    string? Home,
    long? UsedBytes,
    long? LimitBytes,
    long? OwnLimitMegabytes,
    DateTime? CountedAt
);
