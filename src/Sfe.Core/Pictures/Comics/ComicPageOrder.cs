using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Pictures.Comics;

/// <summary>
/// The reading order of a comic's pages: their paths in the archive compared folder by folder, each name in natural
/// order (<see cref="NaturalComparer"/>: "page 2" before "page 10", case aside), then as written, so that two names
/// never tie. A page of a folder comes where its folder's name falls among the names beside it.
/// </summary>
public sealed class ComicPageOrder : IComparer<string>
{
    /// <summary>The order: it has no state.</summary>
    public static ComicPageOrder Instance { get; } = new();

    /// <inheritdoc/>
    public int Compare(string? x, string? y)
    {
        var left = Segments(x);
        var right = Segments(y);
        for (var i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            var natural = NaturalComparer.Instance.Compare(left[i], right[i]);
            if (natural != 0)
                return natural;
        }

        return left.Length != right.Length ? left.Length.CompareTo(right.Length) : string.CompareOrdinal(x, y);
    }

    private static string[] Segments(string? path) =>
        (path ?? string.Empty).Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
}
