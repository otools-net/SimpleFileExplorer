namespace Otools.Net.Sfe.Core.Files.Quotas;

/// <summary>A home folder with a storage limit, and what it holds (counted, plus what SFE wrote since).</summary>
/// <param name="UserId">The account whose home folder it is.</param>
/// <param name="Home">The home folder (root-relative).</param>
/// <param name="LimitBytes">Its limit.</param>
/// <param name="UsedBytes">What it holds.</param>
public sealed record QuotaRoom(int UserId, string Home, long LimitBytes, long UsedBytes);
