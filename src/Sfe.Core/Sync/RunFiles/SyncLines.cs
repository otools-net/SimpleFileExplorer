using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Sync.RunFiles;

/// <summary>
/// Files of one JSON item per line that a sync run writes as it walks (what it will delete, a dry run's list), read
/// back one item at a time or a page at a time: a run never holds them in memory, however many there are.
/// </summary>
public static class SyncLines
{
    private const int ChunkSize = 64 * 1024;

    /// <summary>How the lines are written and read: web defaults, enums as camel-case words.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>A new file (replacing one there), its folder made.</summary>
    internal static FileStream Create(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, ChunkSize, useAsync: true);
    }

    /// <summary>Every item of the file, in order.</summary>
    public static async IAsyncEnumerable<T> ReadAsync<T>(
        string path,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        await using var stream = Open(path);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.Length > 0)
                yield return JsonSerializer.Deserialize<T>(line, Json)!;
        }
    }

    /// <summary>
    /// Up to <paramref name="limit"/> items from the byte <paramref name="after"/> on, and where the next page starts
    /// (null at the end). A line still being written is left for the next page.
    /// </summary>
    public static async Task<(List<T> Items, long? Next)> PageAsync<T>(
        string path,
        long after,
        int limit,
        CancellationToken cancellationToken
    )
    {
        await using var stream = Open(path);
        if (after < 0 || after >= stream.Length)
            return ([], null);
        stream.Position = after;
        var items = new List<T>();
        var line = new MemoryStream();
        var (start, position) = (after, after);
        var chunk = new byte[ChunkSize];
        int read;
        while (items.Count < limit && (read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            for (var i = 0; i < read && items.Count < limit; i++)
            {
                position++;
                if (chunk[i] != (byte)'\n')
                {
                    line.WriteByte(chunk[i]);
                    continue;
                }
                if (line.Length > 0)
                    items.Add(JsonSerializer.Deserialize<T>(line.GetBuffer().AsSpan(0, (int)line.Length), Json)!);
                line.SetLength(0);
                start = position;
            }
        }
        return (items, start < stream.Length ? start : null);
    }

    private static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, ChunkSize, useAsync: true);
}
