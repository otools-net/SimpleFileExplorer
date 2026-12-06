namespace Otools.Net.Sfe.Api.Security.SessionCookies;

/// <summary>Where a session written by <see cref="SfeSession.SignInAsync"/> comes from.</summary>
/// <param name="RowId">The session's row when it goes on (a renewal); null for a new one.</param>
/// <param name="Via">How it was opened (<see cref="SfeSession.ViaClaim"/>); null with a password.</param>
public sealed record SessionOrigin(string? RowId = null, string? Via = null)
{
    /// <summary>A session opened by single sign-on.</summary>
    public static SessionOrigin SingleSignOn { get; } = new(Via: SfeSession.SingleSignOn);

    /// <summary>A session opened by a trusted proxy's header naming the person of <paramref name="key"/>.</summary>
    /// <param name="key">The person's key.</param>
    /// <param name="rowId">A session row of theirs to go on with; null for a new one.</param>
    public static SessionOrigin Proxy(string key, string? rowId) => new(rowId, SfeSession.ProxyPrefix + key);
}
