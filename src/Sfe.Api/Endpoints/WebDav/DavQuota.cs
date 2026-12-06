namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The space of a folder's volume for <c>quota-used-bytes</c> and <c>quota-available-bytes</c> (RFC 4331): used,
/// and free above the margin that copies and uploads keep (<c>Files:MinimumFreeSpaceMegabytes</c>).
/// </summary>
/// <param name="Used">Bytes used on the volume.</param>
/// <param name="Available">Bytes that may still be written.</param>
public sealed record DavQuota(long Used, long Available);
