namespace Otools.Net.Sfe.Core.Files.TextFiles;

/// <summary>A library file read whole for a viewer or an editor, or found too large to be.</summary>
/// <param name="Bytes">The content; null when the file is larger than asked (<see cref="TooLarge"/>).</param>
/// <param name="Version">Null when the file was too large to be read.</param>
/// <param name="Size">The file's size in bytes.</param>
/// <param name="Modified">Its last modification time (UTC).</param>
public sealed record FileRead(byte[]? Bytes, FileVersion? Version, long Size, DateTime Modified)
{
    /// <summary>The file was larger than asked: its content was not read.</summary>
    public bool TooLarge => Bytes is null;
}
