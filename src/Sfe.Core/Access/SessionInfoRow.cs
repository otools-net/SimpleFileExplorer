namespace Otools.Net.Sfe.Core.Access;

/// <summary>A session as its account and administrators see it.</summary>
public sealed record SessionInfoRow(string Id, DateTime Created, DateTime LastUsed, string? Address, string? Browser);
