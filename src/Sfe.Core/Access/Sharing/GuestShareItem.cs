namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// One item of a share of items: its position (its name in the guests' paths) and its root-relative path.
/// </summary>
public sealed record GuestShareItem(int Position, string Path);
