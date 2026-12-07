using System.Text.Json;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Activity;

/// <summary>The names kept on a line of the activity (<see cref="ActivityEntry.Names"/>): a JSON array.</summary>
public static class ActivityNames
{
    /// <summary>The names of <paramref name="json"/>; none when it is null or unreadable.</summary>
    public static IReadOnlyList<string> Read(string? json)
    {
        if (string.IsNullOrEmpty(json))
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>The names of <paramref name="json"/> and then <paramref name="more"/>, at most the first few.</summary>
    public static string? Merge(string? json, IReadOnlyList<string> more)
    {
        var names = Read(json).ToList();
        foreach (var name in more)
        {
            if (names.Count >= ActivityEntry.MaxNames)
                break;
            if (!names.Contains(name, StringComparer.Ordinal))
                names.Add(name);
        }
        return names.Count == 0 ? null : JsonSerializer.Serialize(names);
    }
}
