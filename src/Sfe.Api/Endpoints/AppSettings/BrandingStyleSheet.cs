using System.Security.Cryptography;
using System.Text;
using Otools.Net.Sfe.Core.Branding;

namespace Otools.Net.Sfe.Api.Endpoints.AppSettings;

/// <summary>
/// The style sheet of the accent colour (agents/docs/features/branding.md, <c>/branding.css</c>), linked by
/// <c>index.html</c> before the app's own styles load, so that the first paint already has the server's colour: no
/// script, nothing inline (the CSP's <c>style-src 'self'</c>). Its rules are a step more specific than
/// <c>styles/base/colors.css</c>, so they win in whichever order the sheets arrive. Empty without an accent.
/// </summary>
public static class BrandingStyleSheet
{
    /// <summary>The style sheet of <paramref name="accent"/>.</summary>
    public static string Of(AccentShades? accent)
    {
        if (accent is null)
            return "/* SFE's own colours. */\n";
        return "/* The accent colour of Administration › Interface › Branding. */\n"
            + $":root:root {{ {Properties(accent.Dark)} }}\n"
            + $":root:root[data-theme='light'] {{ {Properties(accent.Light)} }}\n";
    }

    /// <summary>The ETag of <paramref name="css"/>: a hash of its text.</summary>
    public static string VersionOf(string css) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(css)).AsSpan(0, 8));

    // The values are colours parsed and written back (#rrggbb): nothing typed reaches the sheet as it was typed.
    private static string Properties(AccentShade shade) =>
        $"--accent: {shade.Color}; --accent-contrast: {shade.TextColor};";
}
