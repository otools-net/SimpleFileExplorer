namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>Who holds a WebDAV lock.</summary>
/// <param name="Account">The account: only its requests may use the lock's token or remove the lock.</param>
/// <param name="AccessToken">The access token the lock was taken with, for the log.</param>
/// <param name="Owner">
/// What the client said of itself (<c>owner</c>), as an XML fragment given back as it came, at most 1 KB; null when
/// it said nothing.
/// </param>
public sealed record DavLockHolder(int Account, int? AccessToken, string? Owner);
