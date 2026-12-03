using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Api.Security.PlayerLinks;

/// <summary>
/// What a link's token holds: signed and encrypted, it cannot be read, changed or widened to another file.
/// </summary>
/// <param name="Tenant">The library.</param>
/// <param name="User">The account that asked for the link; null for a visitor without one (checked against the guests'
/// rights).</param>
/// <param name="Stamp">The account's security stamp then: a new password or a disabled account ends every link it gave
/// out.</param>
/// <param name="Path">The file, relative to the library root.</param>
/// <param name="Link">Its row (<c>ShareLinkStore</c>), revocable one by one; null for links made before the
/// rows.</param>
public sealed record FileLinkClaims(
    [property: JsonPropertyName("t")] int Tenant,
    [property: JsonPropertyName("u")] int? User,
    [property: JsonPropertyName("s")] string? Stamp,
    [property: JsonPropertyName("p")] string Path,
    [property: JsonPropertyName("i")] long? Link = null
);
