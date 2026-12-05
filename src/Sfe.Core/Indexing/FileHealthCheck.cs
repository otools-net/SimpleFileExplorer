using Otools.Net.Sfe.Core.Connections.Previews;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>
/// What a scan finds wrong with a file (<see cref="FileHealthFlags"/>), from its name and from the first bytes it
/// already read for the fingerprint: nothing more is read but for files that have no fingerprint made
/// (agents/docs/features/library-health.md).
/// </summary>
public static class FileHealthCheck
{
    /// <summary>
    /// The extensions whose content is checked, and what it must be: a picture, or a video or audio file (one family:
    /// containers hold either). <c>Strict</c>: content <see cref="MediaSniffer"/> doesn't know counts as a mismatch,
    /// as every file of the format starts with a signature it knows; otherwise only content of the other family does
    /// (QuickTime files may start with atoms it doesn't list, MP3 files with junk before the first frame). Formats
    /// whose signatures it doesn't know (and <c>.ts</c>, also TypeScript) are not checked.
    /// </summary>
    private static readonly Dictionary<string, (bool Picture, bool Strict)> Checked = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        [".jpg"] = (true, true),
        [".jpeg"] = (true, true),
        [".png"] = (true, true),
        [".gif"] = (true, true),
        [".bmp"] = (true, true),
        [".tif"] = (true, true),
        [".tiff"] = (true, true),
        [".webp"] = (true, true),
        [".avif"] = (true, true),
        [".heic"] = (true, true),
        [".heif"] = (true, true),
        [".mp4"] = (false, true),
        [".m4v"] = (false, true),
        [".m4a"] = (false, true),
        [".3gp"] = (false, true),
        [".mkv"] = (false, true),
        [".webm"] = (false, true),
        [".avi"] = (false, true),
        [".wmv"] = (false, true),
        [".flv"] = (false, true),
        [".mpg"] = (false, true),
        [".mpeg"] = (false, true),
        [".flac"] = (false, true),
        [".wav"] = (false, true),
        [".ogg"] = (false, true),
        [".opus"] = (false, true),
        [".mov"] = (false, false),
        [".mp3"] = (false, false),
        [".aac"] = (false, false),
    };

    /// <summary>Whether the content of files with this extension is checked (<see cref="ContentFlags"/>).</summary>
    public static bool ChecksContent(string extension) => Checked.ContainsKey(extension);

    /// <summary><see cref="FileHealthFlags.RefusedName"/> for a name Windows or another system refuses.</summary>
    /// <remarks>
    /// The portable rules of <see cref="FileNames.Check"/> whatever the server and the setting: the term is about
    /// copying the library elsewhere.
    /// </remarks>
    public static int NameFlags(string fileName) =>
        FileNames.Check(fileName, portable: true) is null ? FileHealthFlags.None : FileHealthFlags.RefusedName;

    /// <summary>
    /// <see cref="FileHealthFlags.ExtensionMismatch"/> when <paramref name="start"/> (the file's first
    /// <see cref="MediaSniffer.StartLength"/> bytes, or all of it) is not what <paramref name="extension"/> says.
    /// </summary>
    public static int ContentFlags(string extension, ReadOnlySpan<byte> start)
    {
        if (!Checked.TryGetValue(extension, out var expected))
            return FileHealthFlags.None;
        var kind = MediaSniffer.DetectStart(start);
        var matches = kind switch
        {
            null => !expected.Strict,
            ItemKind.Image => expected.Picture,
            _ => !expected.Picture,
        };
        return matches ? FileHealthFlags.None : FileHealthFlags.ExtensionMismatch;
    }
}
