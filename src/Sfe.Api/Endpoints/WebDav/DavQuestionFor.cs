namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>What a PROPFIND's answer is written from, besides its items.</summary>
/// <param name="Ask">What it asks for.</param>
/// <param name="Quota">The quota of the folder asked for, when it asks for one.</param>
/// <param name="Locks">The space's locks, for <c>lockdiscovery</c>; null: none shown.</param>
public sealed record DavQuestionFor(DavPropfind Ask, DavQuota? Quota, DavLockView? Locks);
