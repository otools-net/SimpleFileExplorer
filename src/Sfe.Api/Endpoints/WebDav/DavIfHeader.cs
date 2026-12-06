namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The <c>If</c> header (RFC 4918, §10.4), read with a bounded grammar (agents/docs/features/webdav-server-security.md,
/// "Header parsing"): untagged lists <c>(…) (…)</c>, about the request's own address, or tagged ones
/// <c>&lt;address&gt; (…)</c>; each list holds lock tokens <c>&lt;urn:uuid:…&gt;</c> and ETags <c>["…"]</c>, each
/// maybe after <c>Not</c>. At most 8 KB, 20 lists of 20 conditions; anything else is unreadable (400).
/// </summary>
public static class DavIfHeader
{
    /// <summary>The longest header read.</summary>
    public const int MaxLength = 8 * 1024;

    /// <summary>The most lists a header may hold.</summary>
    public const int MaxLists = 20;

    /// <summary>The most conditions a list may hold.</summary>
    public const int MaxConditions = 20;

    /// <summary>The lists of <paramref name="header"/>; null when it isn't one this grammar reads.</summary>
    public static IReadOnlyList<DavIfList>? Parse(string header)
    {
        if (header.Length > MaxLength)
            return null;
        var at = 0;
        bool? tagged = null;
        string? resource = null;
        List<DavIfList> lists = [];
        while (SkipSpaces(header, ref at) < header.Length)
        {
            if (header[at] == '<')
            {
                if (tagged == false || Angled(header, ref at) is not { } tag || Next(header, ref at) != '(')
                    return null;
                (tagged, resource) = (true, tag);
            }
            else if (header[at] != '(' || ListOf(header, ref at) is not { } conditions || lists.Count == MaxLists)
            {
                return null;
            }
            else
            {
                tagged ??= false;
                lists.Add(new DavIfList(resource, conditions));
            }
        }
        return lists.Count == 0 ? null : lists;
    }

    /// <summary>A list from its <c>(</c> to its <c>)</c>; null when it isn't one.</summary>
    private static List<DavIfCondition>? ListOf(string header, ref int at)
    {
        at++;
        List<DavIfCondition> conditions = [];
        while (SkipSpaces(header, ref at) < header.Length && header[at] != ')')
        {
            if (conditions.Count == MaxConditions || ConditionOf(header, ref at) is not { } condition)
                return null;
            conditions.Add(condition);
        }
        if (at >= header.Length || conditions.Count == 0)
            return null;
        at++;
        return conditions;
    }

    private static DavIfCondition? ConditionOf(string header, ref int at)
    {
        var not = string.Compare(header, at, "Not", 0, 3, StringComparison.OrdinalIgnoreCase) == 0;
        if (not)
        {
            at += 3;
            SkipSpaces(header, ref at);
        }
        if (at >= header.Length)
            return null;
        if (header[at] == '<')
            return Angled(header, ref at) is { } token ? new DavIfCondition(not, token, null) : null;
        if (header[at] == '[')
            return ETagOf(header, ref at) is { } etag ? new DavIfCondition(not, null, etag) : null;
        return null;
    }

    /// <summary><c>&lt;…&gt;</c>: what is between, not empty; null when it isn't closed.</summary>
    private static string? Angled(string header, ref int at)
    {
        var end = header.IndexOf('>', at + 1);
        if (end < 0 || end == at + 1)
            return null;
        var inside = header[(at + 1)..end];
        at = end + 1;
        return inside.Any(char.IsWhiteSpace) ? null : inside;
    }

    /// <summary><c>[W/"…"]</c>: the ETag, with its quotes; null when it isn't one.</summary>
    private static string? ETagOf(string header, ref int at)
    {
        var start = at + 1;
        var quote = string.CompareOrdinal(header, start, "W/", 0, 2) == 0 ? start + 2 : start;
        if (quote >= header.Length || header[quote] != '"')
            return null;
        var close = header.IndexOf('"', quote + 1);
        if (close < 0 || close + 1 >= header.Length || header[close + 1] != ']')
            return null;
        at = close + 2;
        return header[start..(close + 1)];
    }

    /// <summary>The next character after spaces (moved past), or <c>\0</c> at the end.</summary>
    private static char Next(string header, ref int at) =>
        SkipSpaces(header, ref at) < header.Length ? header[at] : '\0';

    private static int SkipSpaces(string header, ref int at)
    {
        while (at < header.Length && header[at] is (' ' or '\t'))
            at++;
        return at;
    }
}
