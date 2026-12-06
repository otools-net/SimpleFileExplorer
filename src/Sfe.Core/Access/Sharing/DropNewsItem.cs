namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>Files a drop link received that its owner wasn't told of.</summary>
/// <param name="Id">The link.</param>
/// <param name="Label">Its title; null: its folder's name.</param>
/// <param name="Path">Its folder, root-relative.</param>
/// <param name="Files">How many files arrived since the owner was last told.</param>
/// <param name="LastDropped">When the last of them arrived (UTC).</param>
public sealed record DropNewsItem(long Id, string? Label, string Path, int Files, DateTime? LastDropped);
