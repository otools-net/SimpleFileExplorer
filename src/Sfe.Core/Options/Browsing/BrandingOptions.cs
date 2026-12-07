namespace Otools.Net.Sfe.Core.Options.Browsing;

/// <summary>
/// How the server presents itself (agents/docs/features/branding.md): its name and accent colour, server settings set
/// in Administration › Interface › Branding. The logo and the sign-in page's picture are files beside the settings
/// file (<see cref="Branding.BrandingImages"/>), not options.
/// </summary>
public sealed class BrandingOptions
{
    /// <summary>The longest name accepted.</summary>
    public const int MaxNameLength = 40;

    /// <summary>
    /// The server's name, shown in the top bar, on the sign-in page and in the browser's tab instead of "SFE"; empty
    /// for SFE's own.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The accent colour (<c>#rrggbb</c>) of buttons, links and selections; empty for SFE's own amber. Each theme gets
    /// a shade of it that stands out from its background (<see cref="Branding.AccentShades"/>).
    /// </summary>
    public string? Accent { get; set; }
}
