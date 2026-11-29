using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The names Drive items are shown by in SFE's paths. Drive addresses items by id and lets a folder hold several of
/// one name, and a name hold a <c>/</c>: such an item is shown with its id in the name, before the extension
/// (<c>Report [~1a2B3c].pdf</c>), so every path names one item. Items sharing a name get the shortest start of their
/// id telling them apart (at least <see cref="ShortId"/> characters); a name a path can't hold (a <c>/</c>, a
/// <c>\</c>, a control character, <c>.</c> or <c>..</c>) is shown with look-alike characters and the whole id.
/// </summary>
internal static partial class DriveNames
{
    /// <summary>The fewest characters of an id shown for items of the same name.</summary>
    public const int ShortId = 6;

    /// <summary>The names to show for <paramref name="items"/> (id, name), in their order.</summary>
    public static string[] Shown(IReadOnlyList<(string Id, string Name)> items)
    {
        var shown = new string[items.Count];
        var groups = Enumerable.Range(0, items.Count).GroupBy(i => items[i].Name, StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var ids = group.Select(i => items[i].Id).ToList();
            foreach (var i in group)
            {
                var (id, name) = items[i];
                shown[i] =
                    NeedsWholeId(name) ? WithId(Plain(name), id)
                    : ids.Count > 1 ? WithId(name, UniqueStart(id, ids))
                    : name;
            }
        }
        return shown;
    }

    /// <summary>
    /// A name of a path shown with an id: the name Drive has (look-alike characters left as they are) and the id
    /// or its start; null for a plain name.
    /// </summary>
    public static (string Name, string Id)? Parse(string shown) =>
        Marked().Match(shown) is { Success: true } match
            ? (match.Groups["stem"].Value + match.Groups["ext"].Value, match.Groups["id"].Value)
            : null;

    /// <summary>The name shown for one item of <paramref name="name"/> with the whole <paramref name="id"/>.</summary>
    public static string WithWholeId(string name, string id) => WithId(Plain(name), id);

    /// <summary>A name a path can't hold as it is: shown with the whole id.</summary>
    public static bool NeedsWholeId(string name) => name is "" or "." or ".." || Plain(name) != name;

    /// <summary>
    /// Names close enough that Drive's order by name may mix them (case, accents): a folder's pages are cut
    /// between such runs, never inside one, so items of one name are always shown in one page.
    /// </summary>
    public static string RunKey(string name)
    {
        var decomposed = name.ToUpperInvariant().Normalize(NormalizationForm.FormD);
        var key = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                key.Append(c);
        }
        return key.ToString();
    }

    /// <summary>The name with look-alikes for what a path can't hold: <c>∕</c>, <c>⧵</c>, <c>�</c>.</summary>
    private static string Plain(string name) => string.Create(name.Length, name, (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                span[i] = source[i] switch
                {
                    '/' => '∕',
                    '\\' => '⧵',
                    var c when char.IsControl(c) => '�',
                    var c => c,
                };
            }
        });

    private static string WithId(string name, string id)
    {
        var dot = name.LastIndexOf('.');
        var extension = dot > 0 ? name[dot..] : "";
        return Extension().IsMatch(extension) ? $"{name[..dot]} [~{id}]{extension}" : $"{name} [~{id}]";
    }

    private static string UniqueStart(string id, IReadOnlyList<string> ids)
    {
        for (var length = Math.Min(ShortId, id.Length); length < id.Length; length++)
        {
            var start = id[..length];
            if (ids.Count(other => other.StartsWith(start, StringComparison.Ordinal)) == 1)
                return start;
        }
        return id;
    }

    [GeneratedRegex(@"^\.[^.\s]{1,8}$")]
    private static partial Regex Extension();

    [GeneratedRegex(@"^(?<stem>.*) \[~(?<id>[A-Za-z0-9_-]{6,})\](?<ext>\.[^.\s]{1,8})?$")]
    private static partial Regex Marked();
}
