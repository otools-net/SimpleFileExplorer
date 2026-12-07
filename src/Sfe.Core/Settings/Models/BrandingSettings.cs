using Otools.Net.Sfe.Core.Branding;
using Otools.Net.Sfe.Core.Options.Browsing;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>
/// The editable part of <see cref="BrandingOptions"/>: server settings, for its administrators
/// (agents/docs/features/branding.md).
/// </summary>
public sealed class BrandingSettings
{
    /// <inheritdoc cref="BrandingOptions.Name"/>
    public string? Name { get; set; }

    /// <inheritdoc cref="BrandingOptions.Accent"/>
    public string? Accent { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static BrandingSettings From(BrandingOptions options) =>
        new() { Name = options.Name, Accent = options.Accent };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(BrandingOptions options)
    {
        options.Name = Name;
        options.Accent = Accent;
    }

    /// <summary>Trimmed, empty as null; a colour in lower case, six digits (<c>#abc</c> is <c>#aabbcc</c>).</summary>
    public void Normalize()
    {
        Name = string.IsNullOrWhiteSpace(Name) ? null : Name.Trim();
        Accent = string.IsNullOrWhiteSpace(Accent) ? null : RgbColor.Parse(Accent)?.ToString() ?? Accent.Trim();
    }

    /// <summary>What is wrong with each value, by setting key; nothing when they are fine.</summary>
    public IEnumerable<(string Key, string Message)> Errors()
    {
        if (Name is { Length: > BrandingOptions.MaxNameLength })
        {
            yield return ("branding.name", $"The name can have up to {BrandingOptions.MaxNameLength} characters.");
        }
        else if (Name is not null && Name.Any(char.IsControl))
        {
            yield return ("branding.name", "The name must be on one line.");
        }

        if (Accent is not null && RgbColor.Parse(Accent) is null)
            yield return ("branding.accent", "Choose a colour, written as # and six hexadecimal digits (#2f6fe0).");
    }
}
