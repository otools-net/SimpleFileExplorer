using System.Globalization;

namespace Otools.Net.Sfe.Core.Files.Playlists;

/// <summary>
/// Reads M3U and M3U8 playlists (agents/docs/features/playlists.md), as the format is publicly described: one entry
/// per line; lines starting with <c>#</c> are comments or directives, of which only <c>#EXTINF:seconds,title</c> is
/// read (it describes the entry that follows). Anything else (<c>#EXTM3U</c>, <c>#PLAYLIST</c>, <c>#EXTGRP</c>, the
/// attributes of an <c>#EXTINF</c>) is skipped.
/// </summary>
public static class PlaylistParser
{
    /// <summary>
    /// The entries of <paramref name="text"/>, at most <paramref name="max"/>; <paramref name="truncated"/> when it
    /// holds more.
    /// </summary>
    public static IReadOnlyList<PlaylistLine> Parse(string text, int max, out bool truncated)
    {
        var lines = new List<PlaylistLine>();
        (string? Title, double? Duration) info = (null, null);
        truncated = false;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim().TrimStart('﻿');
            if (line.Length == 0)
                continue;
            if (line.StartsWith('#'))
            {
                if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
                    info = ExtInf(line["#EXTINF:".Length..]);
                continue;
            }
            if (lines.Count == max)
            {
                truncated = true;
                break;
            }
            lines.Add(new PlaylistLine(line, info.Title, info.Duration));
            info = (null, null);
        }
        return lines;
    }

    /// <summary>
    /// <c>123 tvg-id="x",Artist - Title</c>: the seconds before the first space or comma, the title after the first
    /// comma that is outside quotes.
    /// </summary>
    private static (string? Title, double? Duration) ExtInf(string value)
    {
        var comma = TitleComma(value);
        var head = comma < 0 ? value : value[..comma];
        var end = head.IndexOfAny([' ', '\t']);
        var seconds = end < 0 ? head : head[..end];
        double? duration =
            double.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0
                ? parsed
                : null;
        var title = comma < 0 ? null : value[(comma + 1)..].Trim();
        return (string.IsNullOrEmpty(title) ? null : title, duration);
    }

    private static int TitleComma(string value)
    {
        var quoted = false;
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '"')
                quoted = !quoted;
            else if (value[i] == ',' && !quoted)
                return i;
        }
        return -1;
    }
}
