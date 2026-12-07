namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// What SFE uses of the image resources of a Photoshop document, or of a Photoshop EPS file (Adobe Photoshop File
/// Formats Specification, "Image Resources Section"): the thumbnail Photoshop saved (resource 1036, JPEG) and whether
/// the composite picture is real (resource 1057, version info: a document saved without "Maximize compatibility" has
/// none worth showing).
/// </summary>
/// <param name="Thumbnail">The thumbnail's JPEG; null when there is none.</param>
/// <param name="HasRealComposite">What the version info says; null when there is none (older documents).</param>
internal sealed record PhotoshopResources(byte[]? Thumbnail, bool? HasRealComposite)
{
    /// <summary>The thumbnail resource (Photoshop 5.0 and later; 1033, BGR, is older and not read).</summary>
    private const ushort ThumbnailId = 1036;

    /// <summary>The version info resource (Photoshop 6.0 and later).</summary>
    private const ushort VersionInfoId = 1057;

    /// <summary>The thumbnail resource's header before its JFIF data (format, sizes, bits, planes).</summary>
    private const int ThumbnailHeader = 28;

    /// <summary>Format 1 of the thumbnail resource: JPEG (0 is raw RGB, never written by Photoshop).</summary>
    private const uint JpegFormat = 1;

    /// <summary>The largest thumbnail read: Photoshop's are 160 pixels a side, a few kilobytes.</summary>
    private const int MaxThumbnailBytes = 4 << 20;

    /// <summary>Resources looked at, at most.</summary>
    private const int MaxBlocks = 4096;

    public static PhotoshopResources Empty { get; } = new(null, null);

    /// <summary>
    /// The resources in the <paramref name="length"/> bytes from <paramref name="stream"/>'s position; the stream is
    /// left at their end. Resources SFE doesn't use are skipped by seeking.
    /// </summary>
    /// <exception cref="FormatException">A resource is malformed.</exception>
    /// <exception cref="EndOfStreamException">The file is cut short.</exception>
    public static PhotoshopResources Read(Stream stream, long length)
    {
        var end = stream.Position + length;
        if (length < 0 || end > stream.Length)
            throw new FormatException("The image resources reach past the end of the file.");
        byte[]? thumbnail = null;
        bool? hasRealComposite = null;
        for (var blocks = 0; blocks < MaxBlocks && end - stream.Position >= 12; blocks++)
        {
            if (ReadBlockHeader(stream) is not { } block || block.Size > end - stream.Position)
                break;
            var next = stream.Position + block.Size + (block.Size & 1);
            if (block.Id == ThumbnailId)
                thumbnail = ReadThumbnail(stream, block.Size);
            else if (block.Id == VersionInfoId && block.Size >= 5)
                hasRealComposite = ReadHasRealComposite(stream);
            stream.Position = Math.Min(next, end);
        }

        stream.Position = end;
        return new PhotoshopResources(thumbnail, hasRealComposite);
    }

    /// <summary>The resources in <paramref name="bytes"/> (an EPS file's Photoshop comments, decoded).</summary>
    public static PhotoshopResources Read(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        return Read(stream, bytes.Length);
    }

    private readonly record struct BlockHeader(ushort Id, long Size);

    /// <summary>
    /// Signature, id, padded Pascal name, size; null when the signature isn't letters (not a resource).
    /// </summary>
    private static BlockHeader? ReadBlockHeader(Stream stream)
    {
        Span<byte> signature = stackalloc byte[4];
        stream.ReadExactly(signature);
        // "8BIM" in the specification; other programs write their own letters ("MeSa", "PHUT"…).
        foreach (var letter in signature)
        {
            if (letter is < 0x20 or > 0x7e)
                return null;
        }

        var id = BigEndian.ReadUInt16(stream);
        var nameLength = stream.ReadByte();
        if (nameLength < 0)
            throw new EndOfStreamException("A resource's name is cut short.");
        // The name and its length byte take an even number of bytes.
        BigEndian.Skip(stream, nameLength + ((nameLength + 1) & 1));
        return new BlockHeader(id, BigEndian.ReadUInt32(stream));
    }

    private static byte[]? ReadThumbnail(Stream stream, long size)
    {
        if (size <= ThumbnailHeader || size - ThumbnailHeader > MaxThumbnailBytes)
            return null;
        if (BigEndian.ReadUInt32(stream) != JpegFormat)
            return null;
        BigEndian.Skip(stream, ThumbnailHeader - 4);
        var jpeg = BigEndian.ReadBytes(stream, size - ThumbnailHeader, MaxThumbnailBytes);
        return jpeg is [0xFF, 0xD8, ..] ? jpeg : null;
    }

    private static bool ReadHasRealComposite(Stream stream)
    {
        BigEndian.ReadUInt32(stream);
        return stream.ReadByte() is > 0;
    }
}
