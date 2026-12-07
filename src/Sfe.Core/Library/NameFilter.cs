using System.Globalization;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>
/// The text a folder's listing is narrowed to (agents/docs/features/folder-filter.md): the entries whose name, with
/// its extension, contains it, whatever the case and the accents. Taken as typed: no wildcard nor search term.
/// </summary>
public sealed class NameFilter
{
    /// <summary>Longest text taken; a longer one is refused (no name is that long).</summary>
    public const int MaxLength = 255;

    private const CompareOptions Loose =
        CompareOptions.IgnoreCase
        | CompareOptions.IgnoreNonSpace
        | CompareOptions.IgnoreKanaType
        | CompareOptions.IgnoreWidth;

    private static readonly CompareInfo Invariant = CultureInfo.InvariantCulture.CompareInfo;

    private NameFilter(string text) => Text = text;

    /// <summary>The text, as typed.</summary>
    public string Text { get; }

    /// <summary>The filter of <paramref name="text"/>; null when it is empty (nothing is filtered).</summary>
    public static NameFilter? Of(string? text) => string.IsNullOrEmpty(text) ? null : new NameFilter(text);

    /// <summary>Whether <paramref name="name"/> contains the text, ignoring case and accents.</summary>
    public bool Matches(string name)
    {
        try
        {
            return Invariant.IndexOf(name, Text, Loose) >= 0;
        }
        catch (Exception error) when (error is ArgumentException or PlatformNotSupportedException)
        {
            // Without culture data (invariant globalization) accents can't be folded: case only.
            return name.Contains(Text, StringComparison.OrdinalIgnoreCase);
        }
    }
}
