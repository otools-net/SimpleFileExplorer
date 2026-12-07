namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// The sizes and bounds of an S3 connection's work (agents/docs/features/s3-connections.md). S3's own limits: a part
/// of 5 MB at least (but the last), 10,000 parts, an object of 5 TB, a <c>CopyObject</c> of 5 GB. The tests give
/// smaller ones.
/// </summary>
internal sealed record S3Limits
{
    private const long Mebibyte = 1024 * 1024;

    public static readonly S3Limits Default = new();

    /// <summary>A file this large or larger is sent in parts (<see cref="S3Multipart"/>), one smaller in one
    /// <c>PUT</c>.</summary>
    public long MultipartFrom { get; init; } = 64 * Mebibyte;

    /// <summary>The smallest part sent; larger for a file that would need more than <see cref="MaxParts"/>.</summary>
    public long MinPart { get; init; } = 16 * Mebibyte;

    /// <summary>An object larger than this is copied in ranges: <c>CopyObject</c> takes 5 GB at most.</summary>
    public long CopyMultipartFrom { get; init; } = 5L * 1024 * Mebibyte;

    /// <summary>The range of an object copied in parts.</summary>
    public long CopyPart { get; init; } = 512 * Mebibyte;

    /// <summary>S3's most parts of one upload.</summary>
    public int MaxParts { get; init; } = 10_000;

    /// <summary>S3's largest object: 5 TB.</summary>
    public long MaxObject { get; init; } = 5L * 1024 * 1024 * Mebibyte;

    /// <summary>
    /// The most objects a folder moved, renamed or copied may hold: each is copied on its own (S3 has no folders),
    /// within the request that asked.
    /// </summary>
    public int TreeItems { get; init; } = 1_000;

    /// <summary>The most objects a folder deleted may hold (1,000 go per request).</summary>
    public int DeleteItems { get; init; } = 10_000;

    /// <summary>Objects copied at once in a folder's move or copy.</summary>
    public int CopiesAtOnce { get; init; } = 8;

    /// <summary>The part size of a file of <paramref name="length"/> bytes.</summary>
    public long PartSizeOf(long length)
    {
        var fitting = (length + MaxParts - 1) / MaxParts;
        return Math.Max(MinPart, fitting);
    }
}
