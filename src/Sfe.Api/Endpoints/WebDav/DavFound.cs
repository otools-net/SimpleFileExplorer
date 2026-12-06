namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>A place a WebDAV request names, in its space, with the href the answer gives it.</summary>
/// <param name="Space">The space.</param>
/// <param name="Place">The file or folder.</param>
/// <param name="Href">Its address in the answer.</param>
internal sealed record DavFound(DavSpace Space, DavPlace Place, string Href);
