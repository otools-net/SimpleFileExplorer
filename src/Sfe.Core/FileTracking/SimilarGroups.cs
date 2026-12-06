namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// The groups a <see cref="SimilarComparison"/> keeps until the next one: files as they were indexed when compared.
/// </summary>
internal static class SimilarGroups
{
    /// <summary>A file of a group, as it was indexed when compared.</summary>
    /// <param name="Id">The file's id in the index.</param>
    /// <param name="FullName">Its full path.</param>
    /// <param name="Size">Its size, in bytes.</param>
    /// <param name="Match">Percentage against the group's first file; null for that one.</param>
    /// <param name="Duration">Seconds of picture in a video's trickplay; 0 for a picture.</param>
    internal sealed record StoredMember(int Id, string FullName, long Size, int? Match, int Duration);

    /// <param name="Members">The group's files, the reference first.</param>
    /// <param name="WastedBytes">What deleting all but the biggest file would win back.</param>
    internal sealed record StoredGroup(IReadOnlyList<StoredMember> Members, long WastedBytes);

    /// <summary>A group of these files, with the bytes that all but the biggest take.</summary>
    public static StoredGroup Of(IReadOnlyList<StoredMember> members) =>
        new(members, members.Sum(v => v.Size) - members.Max(v => v.Size));

    /// <summary>Most space to win back first (like the duplicates), then by the path of their first file.</summary>
    public static int MostWastedFirst(StoredGroup a, StoredGroup b) =>
        b.WastedBytes != a.WastedBytes
            ? b.WastedBytes.CompareTo(a.WastedBytes)
            : string.CompareOrdinal(a.Members[0].FullName, b.Members[0].FullName);
}
