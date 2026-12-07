namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>A file (an object) or a folder (a prefix holding objects, or its marker) of a bucket.</summary>
/// <param name="Path">From the bucket's top, without <c>/</c> at either end (empty: the bucket's top).</param>
/// <param name="IsFolder">A folder, else a file.</param>
/// <param name="Size">A file's bytes; null for a folder.</param>
/// <param name="Modified">When a file was written (UTC); null for a folder (S3 keeps no date for them).</param>
internal sealed record S3Entry(string Path, bool IsFolder, long? Size = null, DateTime? Modified = null)
{
    /// <summary>The key of a file, the prefix of a folder (ending in <c>/</c>, empty for the bucket's top).</summary>
    public string Key => IsFolder ? S3Entry.PrefixOf(Path) : Path;

    /// <summary>The prefix of the keys inside a folder.</summary>
    public static string PrefixOf(string path) => path.Length == 0 ? "" : path + "/";
}
