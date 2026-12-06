namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>One condition of an <c>If</c> header's list: a lock token or an ETag, maybe negated (<c>Not</c>).</summary>
/// <param name="Not">The condition holds when the state is <em>not</em> there.</param>
/// <param name="LockToken">A lock token (<c>&lt;urn:uuid:…&gt;</c>, written without its brackets); else null.</param>
/// <param name="ETag">An ETag (<c>["…"]</c>, written with its quotes, <c>W/</c> kept); else null.</param>
public sealed record DavIfCondition(bool Not, string? LockToken, string? ETag);
