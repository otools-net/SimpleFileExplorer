using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// Reads the <see cref="MusicTags"/> of an audio file from its tags, SFE's own reader written from the formats'
/// public specifications: ID3v2 and ID3v1 (MP3, AAC), APE, FLAC's and Ogg's Vorbis comments (FLAC, Vorbis, Opus), MP4
/// atoms (M4A), RIFF INFO (WAV) and ASF (WMA). The format is told by the file's first bytes, not its extension. Only
/// the tags are read: the audio and the pictures are passed by seeking, and a read is bounded (<see cref="MaxBytes"/>,
/// <see cref="Timeout"/>) so that a malformed file can't stall a scan (agents/docs/features/music-tags.md).
/// </summary>
public sealed class MusicTagsReader(ILogger<MusicTagsReader> logger)
{
    /// <summary>
    /// What this reader knows how to read, stored with each file's tags (<c>Files.MusicTagsVersion</c>): raised when
    /// it learns something new, so that the "Read music tags" task reads the files again.
    /// </summary>
    public const int Version = 1;

    /// <summary>Most bytes read from one file: tags are a few kilobytes; pictures are passed, not read.</summary>
    internal long MaxBytes { get; init; } = 16L << 20;

    /// <summary>Longest a read may take; a file on a slow network drive gives up then, and is not read again.</summary>
    internal TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Files of this kind may hold music tags: audio files.</summary>
    public static bool Reads(ItemKind kind) => kind == ItemKind.Audio;

    /// <returns>
    /// The tags, <see cref="MusicTags.None"/> for a file that has none or can't be understood (not read again until it
    /// changes); null when it can't be read now (locked, gone, a disk error), to try again later.
    /// </returns>
    public MusicTags? Read(string fullPath)
    {
        FileStream file;
        try
        {
            file = Open(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(ex, "Cannot open {File} to read its music tags", fullPath);
            return null;
        }

        using (file)
            return TryParse(file, fullPath);
    }

    /// <summary>The tags in <paramref name="stream"/>; what was understood before a failure is kept.</summary>
    internal MusicTags Parse(Stream stream) => TryParse(stream, "a stream");

    /// <summary>
    /// The tags read within the bounds. Any exception is caught: a malformed file must not stop a scan; what was read
    /// before it is kept.
    /// </summary>
    private MusicTags TryParse(Stream file, string fullPath)
    {
        var bounded = new BoundedReadStream(file, MaxBytes, Environment.TickCount64 + (long)Timeout.TotalMilliseconds);
        var tags = new MusicTagsBuilder();
        try
        {
            ReadTags(bounded, tags);
        }
        catch (PhotoReadLimitException ex)
        {
            logger.LogInformation("Stopped reading the music tags of {File}: {Reason}", fullPath, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Music tags of {File} not fully understood", fullPath);
        }
        return tags.Build();
    }

    private static void ReadTags(Stream stream, MusicTagsBuilder tags)
    {
        var start = TagBytes.ReadAt(stream, 0, 16);
        if (Mp4Tags.IsStart(start))
            Mp4Tags.Read(stream, tags);
        else if (OggTags.IsStart(start))
            OggTags.Read(stream, tags);
        else if (RiffTags.IsStart(start))
            RiffTags.Read(stream, tags);
        else if (AsfTags.IsStart(start))
            AsfTags.Read(stream, tags);
        else if (FlacTags.IsStart(start))
            FlacTags.Read(stream, 0, tags);
        else
            ReadTagsAround(stream, tags);
    }

    /// <summary>
    /// MP3, AAC, Monkey's Audio, WavPack and Musepack: an ID3v2 tag at the start (before a FLAC stream, sometimes),
    /// an APE tag and an ID3v1 tag at the end, in that order of trust.
    /// </summary>
    private static void ReadTagsAround(Stream stream, MusicTagsBuilder tags)
    {
        var id3 = Id3v2Tags.Read(stream, 0, tags);
        if (id3 > 0 && FlacTags.IsStart(TagBytes.ReadAt(stream, id3, 4)))
            FlacTags.Read(stream, id3, tags);
        var id3v1 = Id3v1Tags.Find(stream);
        ApeTags.Read(stream, id3v1 is null ? stream.Length : stream.Length - Id3v1Tags.Length, tags);
        if (id3v1 is not null)
            Id3v1Tags.Add(id3v1, tags);
    }

    private static FileStream Open(string fullPath) =>
        new(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 16 << 10);
}
