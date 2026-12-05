using System.Buffers.Binary;
using System.IO.Hashing;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>
/// Cheap content fingerprint used to spot duplicates and moved files: XxHash128 of the first and the last megabyte
/// and of the file's size, written <c>2:</c> + 32 hexadecimal digits (version 2; version 1, before 2.0, was the
/// SHA-1 of the first megabyte alone, 40 digits with no prefix). Files are compared by size and fingerprint, so a
/// difference in the middle of a large file goes unnoticed: removing a duplicate compares the whole files first.
/// </summary>
public static class FileFingerprint
{
    /// <summary>Bytes read at the start and at the end of a file.</summary>
    public const int ChunkSize = 1024 * 1024;

    /// <summary>What every fingerprint of the current version starts with.</summary>
    public const string Prefix = "2:";

    /// <summary>A fingerprint of the current version (not null, not one of before 2.0).</summary>
    public static bool IsCurrent(string? fingerprint) =>
        fingerprint is not null && fingerprint.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>The fingerprint of the file at <paramref name="filePath"/>, of the current version.</summary>
    public static Task<string> ComputeAsync(string filePath, CancellationToken cancellationToken = default) =>
        ComputeAsync(filePath, Memory<byte>.Empty, cancellationToken);

    /// <summary>
    /// The fingerprint of the file at <paramref name="filePath"/>, of the current version; its first bytes are copied
    /// into <paramref name="start"/> on the way (as many as fit, or all of a shorter file), so that the scan checks
    /// them without reading the file again.
    /// </summary>
    public static async Task<string> ComputeAsync(
        string filePath,
        Memory<byte> start,
        CancellationToken cancellationToken
    )
    {
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 1,
            FileOptions.Asynchronous
        );
        var length = stream.Length;
        var hash = new XxHash128();
        var buffer = new byte[ChunkSize];
        var read = await stream.ReadAtLeastAsync(buffer, ChunkSize, throwOnEndOfStream: false, cancellationToken);
        hash.Append(buffer.AsSpan(0, read));
        buffer.AsSpan(0, Math.Min(read, start.Length)).CopyTo(start.Span);
        // The last megabyte, or what the first left of it (a file under 2 MB is read once, whole).
        var tailStart = Math.Max(read, length - ChunkSize);
        if (read == ChunkSize && tailStart < length)
        {
            stream.Position = tailStart;
            read = await stream.ReadAtLeastAsync(buffer, ChunkSize, throwOnEndOfStream: false, cancellationToken);
            hash.Append(buffer.AsSpan(0, read));
        }

        var size = new byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(size, length);
        hash.Append(size);
        return Prefix + Convert.ToHexString(hash.GetCurrentHash());
    }
}
