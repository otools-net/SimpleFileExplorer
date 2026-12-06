using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Otools.Net.Sfe.Core.Indexing.Music;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// What <see cref="MusicTagsReader"/> finds in the committed samples (tests/samples/media/tags*, written by ffmpeg
/// with known tags), in tags written here byte by byte from the specifications, and how it stays within its bounds.
/// </summary>
[TestClass]
public sealed class MusicTagsReaderTests
{
    /// <summary>The tags most samples were given (media.json).</summary>
    private static readonly MusicTags Full = new(
        "Morning Light",
        "The Sample Band",
        "Various Samples",
        "Test Pressings",
        3,
        1,
        2004,
        "Rock"
    );

    private static MusicTagsReader Reader() => new(NullLogger<MusicTagsReader>.Instance);

    [TestMethod]
    [DataRow("tags.flac")]
    [DataRow("tags.ogg")]
    [DataRow("tags.opus")]
    [DataRow("tags.m4a")]
    [DataRow("tags.wma")]
    public void ReadsEveryTagOfEachFormat(string sample)
    {
        Assert.AreEqual(Full, Reader().Read(TestSamples.PathOf(sample)));
    }

    [TestMethod]
    public void ReadsAnId3v24TagInUtf8()
    {
        var tags = Reader().Read(TestSamples.PathOf("tags-id3v24.mp3"));

        Assert.AreEqual(Full with { Title = "Nocturne für Ève" }, tags);
    }

    [TestMethod]
    public void ReadsAnId3v23TagInUtf16WithItsId3v1Tag()
    {
        var tags = Reader().Read(TestSamples.PathOf("tags-id3v23.mp3"));

        Assert.AreEqual(new MusicTags("Second Take", "Ωmega Trio", null, "Live Samples", 7, null, 1999, "Jazz"), tags);
    }

    [TestMethod]
    public void ReadsTheInfoListOfAWav()
    {
        var tags = Reader().Read(TestSamples.PathOf("tags.wav"));

        Assert.AreEqual(Full with { AlbumArtist = null, Disc = null }, tags);
    }

    [TestMethod]
    public void AFileWithoutTagsHasNone()
    {
        Assert.AreEqual(MusicTags.None, Reader().Read(TestSamples.PathOf("sine-440hz-2s.wav")));
        Assert.AreEqual(MusicTags.None, Reader().Parse(new MemoryStream(Encoding.UTF8.GetBytes("plain text"))));
    }

    [TestMethod]
    public void AFileThatCannotBeOpenedIsReadAgainLater()
    {
        Assert.IsNull(Reader().Read(Path.Combine(TestSamples.Folder, "missing.mp3")));
    }

    [TestMethod]
    public void ReadsId3v22NumberedGenresAndTheApeTagBeforeTheId3v1One()
    {
        // An MP3 as old taggers left it: ID3v2.2 at the start, then an APE tag and an ID3v1 tag at the end.
        byte[] id3 = Id3v22(("TT2", "Old Song"), ("TCO", "(17)"), ("TRK", "05/09"));
        byte[] ape = Ape(("Artist", "Ape Artist"), ("Album", "Ape Album"));
        byte[] v1 = Id3v1("v1 title", "v1 artist", "v1 album", "1987", genre: 8);
        var file = new MemoryStream([.. id3, .. new byte[400], .. ape, .. v1]);

        var tags = Reader().Parse(file);

        Assert.AreEqual(new MusicTags("Old Song", "Ape Artist", null, "Ape Album", 5, null, 1987, "Rock"), tags);
    }

    [TestMethod]
    public void ReadsAnUnsynchronisedId3v23Tag()
    {
        // 0xFF before a byte of 0xE0 or more is followed by a 0x00 in an unsynchronised tag: taken out again.
        var title = Text(0, [(byte)'A', 0xFF, 0xE9]);
        var frame = Frame23("TIT2", title);
        var body = Unsynchronise(frame);
        var file = new MemoryStream([.. Header(3, 0x80, body.Length), .. body]);

        Assert.AreEqual(frame.Length + 1, body.Length);
        Assert.AreEqual("Aÿé", Reader().Parse(file).Title);
    }

    [TestMethod]
    [DataRow("(RX)", "Remix")]
    [DataRow("(4)Eurodisco", "Eurodisco")]
    [DataRow("13", "Pop")]
    [DataRow("Chiptune", "Chiptune")]
    [DataRow("(255)", "(255)")]
    public void TurnsId3GenreNumbersIntoNames(string written, string read)
    {
        Assert.AreEqual(read, Id3Genres.FromId3v2(written));
    }

    [TestMethod]
    public void KnowsWinampsGenresToo()
    {
        Assert.AreEqual("Hard Rock", Id3Genres.Name(79));
        Assert.AreEqual("Folk", Id3Genres.Name(80));
        Assert.AreEqual("Synthpop", Id3Genres.Name(147));
        Assert.IsNull(Id3Genres.Name(148));
    }

    [TestMethod]
    public void CutsLongTextsAndKeepsNumbersInRange()
    {
        var builder = new MusicTagsBuilder();
        builder.Set(MusicField.Title, new string('x', 300) + "\u0001");
        builder.Set(MusicField.Artist, "  \t ");
        builder.Set(MusicField.Track, "0");
        builder.Set(MusicField.Disc, "1000");
        builder.Set(MusicField.Year, "99");
        builder.Set(MusicField.Album, "First\0Second");

        var tags = builder.Build();

        Assert.AreEqual(MusicTagsBuilder.MaxTextLength, tags.Title!.Length);
        Assert.IsNull(tags.Artist);
        Assert.IsNull(tags.Track);
        Assert.IsNull(tags.Disc);
        Assert.IsNull(tags.Year);
        Assert.AreEqual("First", tags.Album, "The first of several values.");
    }

    [TestMethod]
    public void PassesAHugePictureFrameWithoutReadingIt()
    {
        // A 20 MB cover picture before the title: skipped by seeking, so the 16 MB bound isn't reached.
        var picture = Frame24("APIC", new byte[20 << 20]);
        var title = Frame24("TIT2", Text(3, Encoding.UTF8.GetBytes("After the cover")));
        byte[] body = [.. picture, .. title];
        var file = new MemoryStream([.. Header(4, 0, body.Length), .. body]);

        Assert.AreEqual("After the cover", Reader().Parse(file).Title);
    }

    [TestMethod]
    public void StopsAtSizesThatGoPastTheTag()
    {
        // A frame claiming more than the tag holds, an Ogg page and an MP4 box claiming more than the file.
        var frame = Frame24("TIT2", Text(3, "x"u8.ToArray()));
        frame[7] = 0x7F;
        byte[] id3 = [.. Header(4, 0, frame.Length), .. frame];
        byte[] mp4 = [0, 0, 0, 16, .. "ftypM4A "u8, 0, 0, 0, 0, 0x7F, 0xFF, 0xFF, 0xFF, .. "moov"u8];
        byte[] ogg = [.. "OggS"u8, 0, 2, .. new byte[20], 1, 255];

        Assert.AreEqual(MusicTags.None, Reader().Parse(new MemoryStream(id3)));
        Assert.AreEqual(MusicTags.None, Reader().Parse(new MemoryStream(mp4)));
        Assert.AreEqual(MusicTags.None, Reader().Parse(new MemoryStream(ogg)));
    }

    [TestMethod]
    public void StopsReadingPastItsByteLimit()
    {
        // An unsynchronised tag must be read whole: 512 kB of it is more than this reader may read.
        var body = new byte[512 << 10];
        var file = new MemoryStream([.. Header(3, 0x80, body.Length), .. body]);
        var reader = new MusicTagsReader(NullLogger<MusicTagsReader>.Instance) { MaxBytes = 64 << 10 };

        Assert.AreEqual(MusicTags.None, reader.Parse(file));
    }

    [TestMethod]
    public void StopsReadingPastItsTime()
    {
        var reader = new MusicTagsReader(NullLogger<MusicTagsReader>.Instance) { Timeout = TimeSpan.Zero };

        // Environment.TickCount64 moves in steps of ~15 ms on Windows: wait for the deadline to be behind.
        Thread.Sleep(50);
        Assert.AreEqual(MusicTags.None, reader.Read(TestSamples.PathOf("tags.flac")));
    }

    [TestMethod]
    public void OnlyAudioFilesAreRead()
    {
        Assert.IsTrue(MusicTagsReader.Reads(Core.Library.ItemKind.Audio));
        Assert.IsFalse(MusicTagsReader.Reads(Core.Library.ItemKind.Video));
    }

    private static byte[] Header(int version, byte flags, int size) =>
        [
            .. "ID3"u8,
            (byte)version,
            0,
            flags,
            (byte)((size >> 21) & 0x7F),
            (byte)((size >> 14) & 0x7F),
            (byte)((size >> 7) & 0x7F),
            (byte)(size & 0x7F),
        ];

    private static byte[] Text(byte encoding, byte[] text) => [encoding, .. text];

    private static byte[] Frame23(string id, byte[] data) =>
        [.. Encoding.ASCII.GetBytes(id), .. BigEndian(data.Length), 0, 0, .. data];

    private static byte[] Frame24(string id, byte[] data) =>
        [.. Encoding.ASCII.GetBytes(id), .. Header(4, 0, data.Length)[6..], 0, 0, .. data];

    private static byte[] Id3v22(params (string Id, string Text)[] frames)
    {
        var body = frames
            .SelectMany(f =>
            {
                var data = Text(0, Encoding.Latin1.GetBytes(f.Text));
                return (byte[])[.. Encoding.ASCII.GetBytes(f.Id), .. BigEndian(data.Length)[1..], .. data];
            })
            .ToArray();
        return [.. Header(2, 0, body.Length), .. body];
    }

    private static byte[] Ape(params (string Key, string Value)[] items)
    {
        var body = items
            .SelectMany(i =>
            {
                var value = Encoding.UTF8.GetBytes(i.Value);
                return (byte[])
                    [
                        .. BitConverter.GetBytes(value.Length),
                        0,
                        0,
                        0,
                        0,
                        .. Encoding.ASCII.GetBytes(i.Key),
                        0,
                        .. value,
                    ];
            })
            .ToArray();
        byte[] footer =
        [
            .. "APETAGEX"u8,
            .. BitConverter.GetBytes(2000),
            .. BitConverter.GetBytes(body.Length + 32),
            .. BitConverter.GetBytes(items.Length),
            0,
            0,
            0,
            0,
            .. new byte[8],
        ];
        return [.. body, .. footer];
    }

    private static byte[] Id3v1(string title, string artist, string album, string year, byte genre)
    {
        var tag = new byte[128];
        "TAG"u8.CopyTo(tag);
        Encoding.Latin1.GetBytes(title).CopyTo(tag, 3);
        Encoding.Latin1.GetBytes(artist).CopyTo(tag, 33);
        Encoding.Latin1.GetBytes(album).CopyTo(tag, 63);
        Encoding.Latin1.GetBytes(year).CopyTo(tag, 93);
        tag[127] = genre;
        return tag;
    }

    private static byte[] BigEndian(int value) =>
        [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

    private static byte[] Unsynchronise(byte[] bytes)
    {
        var written = new List<byte>();
        for (var i = 0; i < bytes.Length; i++)
        {
            written.Add(bytes[i]);
            if (bytes[i] == 0xFF && (i + 1 == bytes.Length || bytes[i + 1] >= 0xE0 || bytes[i + 1] == 0))
                written.Add(0);
        }
        return [.. written];
    }
}
