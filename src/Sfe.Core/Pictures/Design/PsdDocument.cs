namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// What SFE reads of a Photoshop document (PSD, or PSB for large ones): its header, its image resources (the saved
/// thumbnail) and where its composite picture's rows are. Layers are skipped by their length, never read.
/// </summary>
/// <param name="Header">The file header.</param>
/// <param name="Resources">The thumbnail and the version info.</param>
/// <param name="Composite">The composite picture, when SFE can draw it; null otherwise.</param>
internal sealed record PsdDocument(PsdHeader Header, PhotoshopResources Resources, PsdComposite? Composite)
{
    /// <summary>The palette of an indexed document: 256 reds, then 256 greens, then 256 blues.</summary>
    private const int PaletteBytes = 768;

    /// <summary>The document <paramref name="stream"/> holds, from its start; null when it isn't one.</summary>
    /// <param name="stream">The file, seekable.</param>
    /// <param name="fullPath">The file's path, read again when the composite is drawn.</param>
    /// <exception cref="FormatException">A section is malformed.</exception>
    /// <exception cref="EndOfStreamException">The file is cut short.</exception>
    public static PsdDocument? Read(Stream stream, string fullPath)
    {
        if (PsdHeader.Read(stream) is not { } header)
            return null;
        var palette = ReadColorModeData(stream, header);
        var resources = PhotoshopResources.Read(stream, BigEndian.ReadUInt32(stream));
        BigEndian.Skip(stream, header.IsLarge ? (long)BigEndian.ReadUInt64(stream) : BigEndian.ReadUInt32(stream));
        var drawable =
            header.IsDrawable
            && resources.HasRealComposite != false
            && (header.Mode != PsdHeader.Indexed || palette is not null);
        var rows = drawable ? PsdRows.Read(stream, header) : null;
        var composite = rows is null ? null : new PsdComposite(fullPath, header, rows, palette);
        return new PsdDocument(header, resources, composite);
    }

    /// <summary>The palette of an indexed document; null for others (duotone data is skipped too).</summary>
    private static byte[]? ReadColorModeData(Stream stream, PsdHeader header)
    {
        var length = BigEndian.ReadUInt32(stream);
        if (header.Mode != PsdHeader.Indexed || length < PaletteBytes)
        {
            BigEndian.Skip(stream, length);
            return null;
        }

        var palette = BigEndian.ReadBytes(stream, PaletteBytes, PaletteBytes);
        BigEndian.Skip(stream, length - PaletteBytes);
        return palette;
    }
}
