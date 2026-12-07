using Otools.Net.Sfe.Core.Branding;

namespace Otools.Net.Sfe.Api.Endpoints.AppSettings;

/// <summary>How the server presents itself (agents/docs/features/branding.md).</summary>
/// <param name="Name">The server's name in place of "SFE"; null for SFE's own.</param>
/// <param name="Accent">The accent colour and each theme's shade of it; null for SFE's own amber.</param>
/// <param name="Logo">The link of the logo, relative to the app's address, with its version; null without one.</param>
/// <param name="Background">The link of the sign-in page's picture, the same way; null without one.</param>
public sealed record BrandingView(string? Name, AccentShades? Accent, string? Logo, string? Background);
