using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>The editable <see cref="ShareOptions"/>: settings of each space, for its administrators.</summary>
public sealed class ShareSettings
{
    /// <inheritdoc cref="ShareOptions.Enabled"/>
    public bool Enabled { get; set; }

    /// <inheritdoc cref="ShareOptions.MaxDays"/>
    public int MaxDays { get; set; }

    /// <inheritdoc cref="ShareOptions.RequirePassword"/>
    public bool RequirePassword { get; set; }

    /// <inheritdoc cref="ShareOptions.MaxItems"/>
    public int MaxItems { get; set; } = ShareOptions.MaxItemsLimit;

    /// <inheritdoc cref="ShareOptions.MaxDropMegabytes"/>
    public int MaxDropMegabytes { get; set; } = ShareOptions.DefaultMaxDrop;

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static ShareSettings From(ShareOptions options) =>
        new()
        {
            Enabled = options.Enabled,
            MaxDays = options.MaxDays,
            RequirePassword = options.RequirePassword,
            MaxItems = options.MaxItems,
            MaxDropMegabytes = options.MaxDropMegabytes,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(ShareOptions options)
    {
        options.Enabled = Enabled;
        options.MaxDays = MaxDays;
        options.RequirePassword = RequirePassword;
        options.MaxItems = MaxItems;
        options.MaxDropMegabytes = MaxDropMegabytes;
    }

    /// <summary>What is wrong with the values, by setting key; nothing when they are fine.</summary>
    public IEnumerable<(string Key, string Message)> Errors()
    {
        if (MaxDays is < 0 or > ShareOptions.MaxDaysLimit)
        {
            yield return (
                "shares.maxDays",
                $"The longest life of a link is 0 (no limit) to {ShareOptions.MaxDaysLimit} days."
            );
        }
        if (MaxItems is < 1 or > ShareOptions.MaxItemsLimit)
        {
            yield return ("shares.maxItems", $"A link can give 1 to {ShareOptions.MaxItemsLimit} files and folders.");
        }
        if (MaxDropMegabytes is < 0 or > ShareOptions.MaxDropLimit)
        {
            yield return (
                "shares.maxDropMegabytes",
                $"The most that a link can receive is 0 (no maximum) to {ShareOptions.MaxDropLimit} MB."
            );
        }
    }
}
