namespace Otools.Net.Sfe.Core.Access;

/// <summary>A link given to an external player, as its maker and administrators see it.</summary>
public sealed record ShareLinkInfo(long Id, int TenantId, string Path, DateTime Created, DateTime Expires);
