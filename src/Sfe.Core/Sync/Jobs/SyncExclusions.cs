using System.Text;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Sync.Jobs;

/// <summary>
/// The name patterns a sync job leaves out, at its source and at its target (agents/docs/features/sync-jobs.md): a
/// pattern without <c>/</c> is matched against a file's or folder's name at any depth, one with <c>/</c> against its
/// path from the job's folders (a leading <c>/</c> is dropped). <c>*</c> stands for any characters but <c>/</c>,
/// <c>?</c> for one, <c>**</c> for any characters with <c>/</c>; case is ignored. Excluded items are neither copied
/// nor deleted; a folder left out is not walked.
/// </summary>
public sealed class SyncExclusions
{
    /// <summary>The most patterns a job keeps.</summary>
    public const int MaxPatterns = 100;

    /// <summary>The longest pattern, in characters.</summary>
    public const int MaxPatternLength = 200;

    private const RegexOptions Options =
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;

    private readonly Regex[] _names;
    private readonly Regex[] _paths;

    /// <summary>The patterns given, each trimmed; empty ones dropped.</summary>
    public SyncExclusions(IEnumerable<string> patterns)
    {
        var kept = patterns.Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        _names = [.. kept.Where(p => !p.Contains('/')).Select(ToRegex)];
        _paths = [.. kept.Where(p => p.Contains('/')).Select(p => ToRegex(p.TrimStart('/')))];
    }

    /// <summary>No pattern: nothing left out.</summary>
    public static SyncExclusions None { get; } = new([]);

    /// <summary>Whether no pattern leaves anything out.</summary>
    public bool IsEmpty => _names.Length == 0 && _paths.Length == 0;

    /// <summary>The job's patterns as stored (one per line); none for null.</summary>
    public static SyncExclusions Of(string? stored) => stored is null ? None : new(Split(stored));

    /// <summary>The patterns of a stored list, one per line.</summary>
    public static IReadOnlyList<string> Split(string? stored) =>
        stored?.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];

    /// <summary>The patterns as stored: trimmed, blank ones dropped, one per line; null when none.</summary>
    public static string? Join(IEnumerable<string>? patterns)
    {
        var kept = patterns?.Select(p => p.Trim()).Where(p => p.Length > 0).ToList() ?? [];
        return kept.Count == 0 ? null : string.Join('\n', kept);
    }

    /// <summary>What is wrong with a list of patterns, in a sentence; null when it is fine.</summary>
    public static string? Problem(IReadOnlyList<string>? patterns)
    {
        var kept = patterns?.Select(p => p.Trim()).Where(p => p.Length > 0).ToList() ?? [];
        if (kept.Count > MaxPatterns)
            return $"A job leaves out at most {MaxPatterns} patterns.";
        if (kept.FirstOrDefault(p => p.Length > MaxPatternLength || p.Contains('\\')) is { } wrong)
            return $"“{wrong}” is not a pattern: at most {MaxPatternLength} characters, folders split by “/”.";
        return null;
    }

    /// <summary>The item at <paramref name="path"/> (relative to the job's folders) is left out.</summary>
    public bool Excludes(string path)
    {
        if (IsEmpty)
            return false;
        var name = path[(path.LastIndexOf('/') + 1)..];
        return _names.Any(r => r.IsMatch(name)) || _paths.Any(r => r.IsMatch(path));
    }

    private static Regex ToRegex(string pattern)
    {
        var text = new StringBuilder("^");
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c == '*' && i + 1 < pattern.Length && pattern[i + 1] == '*')
            {
                text.Append(".*");
                i++;
            }
            else if (c == '*')
            {
                text.Append("[^/]*");
            }
            else if (c == '?')
            {
                text.Append("[^/]");
            }
            else
            {
                text.Append(Regex.Escape(c.ToString()));
            }
        }
        return new Regex(text.Append('$').ToString(), Options);
    }
}
