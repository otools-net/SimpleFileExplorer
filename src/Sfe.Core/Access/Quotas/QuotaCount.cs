namespace Otools.Net.Sfe.Core.Access.Quotas;

/// <summary>A home folder to count from the index (<see cref="StorageQuotas.DueAsync"/>).</summary>
/// <param name="UserId">The account.</param>
/// <param name="Home">Its home folder (root-relative).</param>
/// <param name="Added">What SFE wrote there when the count began: taken off once the count is in.</param>
/// <param name="OnlyIfGone">Counted only when the folder is no longer there (a folder above it changed).</param>
public sealed record QuotaCount(int UserId, string Home, long Added, bool OnlyIfGone);
