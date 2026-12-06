using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>The editable <see cref="WebDavOptions"/>: settings of each space, for its administrators.</summary>
public sealed class WebDavSettings
{
    /// <inheritdoc cref="WebDavOptions.Enabled"/>
    public bool Enabled { get; set; }

    /// <inheritdoc cref="WebDavOptions.MacMetadata"/>
    public MacMetadata MacMetadata { get; set; }

    /// <inheritdoc cref="WebDavOptions.LockMinutes"/>
    public int LockMinutes { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static WebDavSettings From(WebDavOptions options) =>
        new()
        {
            Enabled = options.Enabled,
            MacMetadata = options.MacMetadata,
            LockMinutes = options.LockMinutes,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(WebDavOptions options)
    {
        options.Enabled = Enabled;
        options.MacMetadata = MacMetadata;
        options.LockMinutes = LockMinutes;
    }
}
