using Otools.Net.Sfe.Core.Access.Quotas;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>The storage of a space's accounts: their home folders, what each holds and its limit.</summary>
/// <param name="DefaultMegabytes">The limit of each home folder in megabytes, unless an account has its own; null or
/// 0 = none.</param>
/// <param name="Accounts">The space's accounts, by name.</param>
public sealed record QuotaList(long? DefaultMegabytes, IReadOnlyList<QuotaView> Accounts);

/// <summary>The space's default limit.</summary>
/// <param name="Megabytes">The limit of each home folder in megabytes; null or 0 = none.</param>
public sealed record QuotaDefaultInput(long? Megabytes);

/// <summary>An account's own limit in the space.</summary>
/// <param name="LimitMegabytes">In megabytes; null follows the space's default, 0 is no limit at all.</param>
public sealed record QuotaLimitInput(long? LimitMegabytes);

/// <summary>The signed-in account's storage in the space.</summary>
/// <param name="Home">Its home folder (root-relative); null when it has none.</param>
/// <param name="UsedBytes">What the home folder holds; null before it is counted.</param>
/// <param name="LimitBytes">Its storage limit; null when it has none.</param>
public sealed record OwnQuota(string? Home, long? UsedBytes, long? LimitBytes);
