using Otools.Net.Sfe.Core.Branding;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Endpoints.AppSettings;

/// <summary>
/// Where the branding comes from: the server's settings and the pictures beside them (bound with
/// <c>[AsParameters]</c> by <see cref="BrandingEndpoints"/>).
/// </summary>
internal sealed record BrandingSources(SettingLayers Layers, BrandingImages Images)
{
    /// <summary>The branding as the server has it now.</summary>
    public BrandingView View()
    {
        var options = Layers.ServerLevel().Branding;
        return new BrandingView(
            string.IsNullOrWhiteSpace(options.Name) ? null : options.Name.Trim(),
            AccentShades.Of(options.Accent),
            LinkOf(BrandingImageKind.Logo),
            LinkOf(BrandingImageKind.Background)
        );
    }

    private string? LinkOf(BrandingImageKind kind) =>
        Images.Find(kind) is { } image
            ? ApiRoutes.Link($"{ApiRoutes.Branding}/{kind.ToString().ToLowerInvariant()}?v={image.Version}")
            : null;
}
