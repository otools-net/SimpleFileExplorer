using static System.FormattableString;

namespace Otools.Net.Sfe.Core.Files.Quotas;

/// <summary>Why something can't be written into a home folder: it would pass the folder's storage limit.</summary>
/// <param name="Home">The home folder (root-relative; empty for the root).</param>
/// <param name="LimitBytes">Its limit.</param>
/// <param name="LeftBytes">The room left in it (0 when it is full or over).</param>
public sealed record QuotaRefusal(string Home, long LimitBytes, long LeftBytes)
{
    /// <summary>
    /// The sentence that says it, about <paramref name="what"/> (a file's name in quotes, "This copy"…).
    /// </summary>
    public string Message(string what) =>
        LeftBytes > 0
            ? $"{what} doesn't fit in the home folder “{Shown}”. Its storage limit is {Size(LimitBytes)}, "
                + $"and only {Size(LeftBytes)} is left."
            : $"{what} doesn't fit in the home folder “{Shown}”, because the folder has reached its storage limit "
                + $"of {Size(LimitBytes)}.";

    private string Shown => Home.Length == 0 ? "/" : Home;

    /// <summary>A size as people read it (B, KB, MB, GB, TB).</summary>
    public static string Size(long bytes) =>
        bytes switch
        {
            < 1024 => Invariant($"{bytes} B"),
            < 1024 * 1024 => Invariant($"{bytes / 1024.0:0.#} KB"),
            < 1024L * 1024 * 1024 => Invariant($"{bytes / 1024.0 / 1024:0.#} MB"),
            < 1024L * 1024 * 1024 * 1024 => Invariant($"{bytes / 1024.0 / 1024 / 1024:0.##} GB"),
            _ => Invariant($"{bytes / 1024.0 / 1024 / 1024 / 1024:0.##} TB"),
        };
}
