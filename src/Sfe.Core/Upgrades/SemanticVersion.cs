using System.Diagnostics.CodeAnalysis;

namespace Otools.Net.Sfe.Core.Upgrades;

/// <summary>
/// <c>major.minor.patch</c> with an optional pre-release (<c>1.3.0-beta.1</c>), as the builds name SFE's versions:
/// a pre-release comes before its release; build metadata (<c>+sha</c>) is ignored.
/// </summary>
public sealed record SemanticVersion(int Major, int Minor, int Patch, string? PreRelease = null)
    : IComparable<SemanticVersion>
{
    /// <summary>Reads <paramref name="text"/>; false when it isn't such a version.</summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out SemanticVersion? version)
    {
        version = null;
        var core = text?.Trim().Split('+')[0];
        if (string.IsNullOrEmpty(core))
            return false;

        var dash = core.IndexOf('-');
        var numbers = (dash < 0 ? core : core[..dash]).Split('.');
        var preRelease = dash < 0 ? null : core[(dash + 1)..];
        if (
            numbers.Length != 3
            || preRelease is ""
            || !int.TryParse(numbers[0], out var major)
            || !int.TryParse(numbers[1], out var minor)
            || !int.TryParse(numbers[2], out var patch)
            || major < 0
            || minor < 0
            || patch < 0
        )
        {
            return false;
        }

        version = new SemanticVersion(major, minor, patch, preRelease);
        return true;
    }

    /// <inheritdoc/>
    public int CompareTo(SemanticVersion? other)
    {
        if (other is null)
            return 1;
        var result = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        if (result != 0)
            return result;
        return (PreRelease, other.PreRelease) switch
        {
            (null, null) => 0,
            (null, _) => 1,
            (_, null) => -1,
            var (a, b) => ComparePreReleases(a, b),
        };
    }

    // SemVer 2.0 §11: dot-separated parts compared in turn, numbers as numbers (rc.9 < rc.10) and before words;
    // a pre-release that runs out of parts first comes first (rc < rc.1).
    private static int ComparePreReleases(string a, string b)
    {
        var left = a.Split('.');
        var right = b.Split('.');
        for (var i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            var result = ComparePart(left[i], right[i]);
            if (result != 0)
                return result;
        }
        return left.Length.CompareTo(right.Length);
    }

    private static int ComparePart(string a, string b)
    {
        var aNumber = a.All(char.IsAsciiDigit);
        var bNumber = b.All(char.IsAsciiDigit);
        return (aNumber, bNumber) switch
        {
            (true, true) => CompareDigits(a.TrimStart('0'), b.TrimStart('0')),
            (true, false) => -1,
            (false, true) => 1,
            _ => string.CompareOrdinal(a, b),
        };
    }

    // Numbers of any length: the longer is larger, else digit by digit.
    private static int CompareDigits(string a, string b) =>
        a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);

    /// <summary><paramref name="a"/> comes before <paramref name="b"/>.</summary>
    public static bool operator <(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) < 0;

    /// <summary><paramref name="a"/> comes after <paramref name="b"/>.</summary>
    public static bool operator >(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) > 0;

    /// <summary><paramref name="a"/> comes before <paramref name="b"/> or is the same.</summary>
    public static bool operator <=(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) <= 0;

    /// <summary><paramref name="a"/> comes after <paramref name="b"/> or is the same.</summary>
    public static bool operator >=(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) >= 0;

    /// <inheritdoc/>
    public override string ToString() =>
        PreRelease is null ? $"{Major}.{Minor}.{Patch}" : $"{Major}.{Minor}.{Patch}-{PreRelease}";
}
