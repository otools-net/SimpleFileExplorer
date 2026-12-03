namespace Otools.Net.Sfe.Core.Access.TokensAndLinks;

/// <summary>One page of links, newest first; <paramref name="Next"/> asks for the page after it.</summary>
public sealed record ShareLinkPage(IReadOnlyList<ShareLinkInfo> Links, long? Next);
