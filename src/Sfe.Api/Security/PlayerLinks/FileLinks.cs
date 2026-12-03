using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Api.Security.PlayerLinks;

/// <summary>
/// Links for external players (VLC, Infuse...), which fetch the file themselves without the browser's cookie: the
/// link carries a token instead, valid for a while (<c>Player:LinkLifetimeMinutes</c>). The token is checked again on
/// every request (players ask for ranges as they seek), against the account and its rights as they are then.
/// </summary>
public sealed class FileLinks(IDataProtectionProvider protection)
{
    private readonly ITimeLimitedDataProtector _protector = protection
        .CreateProtector("Sfe.FileLinks.v1")
        .ToTimeLimitedDataProtector();

    /// <summary>
    /// A link to <paramref name="path"/> that works without a session, until <paramref name="lifetime"/> passes.
    /// </summary>
    /// <param name="tenantId">The library.</param>
    /// <param name="user">The account giving it out; null for a visitor.</param>
    /// <param name="path">The file, relative to the library root.</param>
    /// <param name="lifetime">How long it works.</param>
    /// <param name="row">The link's row (<c>ShareLinkStore.CreateAsync</c>), so that it can be revoked.</param>
    public FileLink Create(int tenantId, SessionUser? user, string path, TimeSpan lifetime, long? row = null)
    {
        var claims = new FileLinkClaims(tenantId, user?.Id, user?.SecurityStamp, path, row);
        var token = _protector.Protect(JsonSerializer.Serialize(claims), lifetime);
        var name = path[(path.LastIndexOf('/') + 1)..];
        var link = ApiRoutes.Link($"files/shared/{token}/{Uri.EscapeDataString(name)}");
        return new FileLink(link, DateTimeOffset.UtcNow + lifetime);
    }

    /// <summary>The claims of a token that is genuine and not expired; null otherwise.</summary>
    public FileLinkClaims? Read(string token)
    {
        try
        {
            return JsonSerializer.Deserialize<FileLinkClaims>(_protector.Unprotect(token, out _));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }
}
