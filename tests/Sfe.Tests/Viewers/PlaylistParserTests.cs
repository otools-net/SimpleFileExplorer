using Otools.Net.Sfe.Core.Files.Playlists;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Tests.Viewers;

/// <summary>
/// Reading M3U playlists and where their entries point (<c>PlaylistParser</c>, <c>PlaylistLocations</c>).
/// </summary>
[TestClass]
public sealed class PlaylistParserTests
{
    [TestMethod]
    public void ReadsTheEntriesWithTheirExtInfLines()
    {
        const string text = """
            #EXTM3U
            #PLAYLIST:Evening
            #EXTINF:95,Ana Lima - Evening walk
            Evening walk.mp3

            #EXTINF:-1 tvg-name="a,b",Radio
            http://radio/stream
            ..\Other\Song.flac
            #EXTGRP:ignored
            """;

        var lines = PlaylistParser.Parse(text.Replace("\n", "\r\n"), 100, out var truncated);

        Assert.IsFalse(truncated);
        Assert.HasCount(3, lines);
        Assert.AreEqual(new PlaylistLine("Evening walk.mp3", "Ana Lima - Evening walk", 95), lines[0]);
        Assert.AreEqual(new PlaylistLine("http://radio/stream", "Radio", null), lines[1]);
        Assert.AreEqual(new PlaylistLine(@"..\Other\Song.flac", null, null), lines[2]);
    }

    [TestMethod]
    public void StopsAtTheMostEntries()
    {
        var lines = PlaylistParser.Parse("a.mp3\nb.mp3\nc.mp3", 2, out var truncated);

        Assert.IsTrue(truncated);
        CollectionAssert.AreEqual(new[] { "a.mp3", "b.mp3" }, lines.Select(l => l.Location).ToArray());
    }

    [TestMethod]
    public void RelativePathsAreReadFromThePlaylistsFolderAndStayInTheLibrary()
    {
        var paths = new LibraryPaths(Path.Combine(Path.GetTempPath(), "sfe-playlist-root"));

        Assert.AreEqual("Music/Lists/a.mp3", Library("a.mp3", "Music/Lists", paths));
        Assert.AreEqual("Music/Rock/b.mp3", Library(@"..\Rock\b.mp3", "Music/Lists", paths));
        Assert.AreEqual("Music/Rock/b.mp3", Library("./../Rock//b.mp3", "Music/Lists", paths));
        Assert.AreEqual("c.mp3", Library("c.mp3", "", paths));
        Assert.AreEqual(PlaylistTarget.Outside, PlaylistLocations.Resolve("../../../x.mp3", "Music/Lists", paths));
        Assert.AreEqual(PlaylistTarget.Outside, PlaylistLocations.Resolve(".sfe/x.mp3", "", paths));
        Assert.AreEqual(PlaylistTarget.Web, PlaylistLocations.Resolve("https://example/x.mp3", "", paths));
        Assert.AreEqual(PlaylistTarget.Web, PlaylistLocations.Resolve("rtsp://cam", "", paths));
    }

    [TestMethod]
    public void AbsolutePathsCountInsideTheLibrarysFolderOfThisServer()
    {
        var root = Path.Combine(Path.GetTempPath(), "sfe-playlist-root");
        var paths = new LibraryPaths(root);
        var inside = Path.Combine(root, "Music", "a b.mp3");

        Assert.AreEqual("Music/a b.mp3", Library(inside, "Lists", paths));
        Assert.AreEqual("Music/a b.mp3", Library(new Uri(inside).AbsoluteUri, "Lists", paths));
        Assert.AreEqual(
            PlaylistTarget.Outside,
            PlaylistLocations.Resolve(Path.Combine(Path.GetTempPath(), "elsewhere.mp3"), "", paths)
        );
        // A path of the other kind of system was written on another computer.
        var foreign = OperatingSystem.IsWindows() ? "/home/me/Music/a.mp3" : @"D:\Music\a.mp3";
        Assert.AreEqual(PlaylistTarget.Outside, PlaylistLocations.Resolve(foreign, "", paths));
    }

    private static string? Library(string location, string folder, LibraryPaths paths)
    {
        var target = PlaylistLocations.Resolve(location, folder, paths);
        Assert.AreEqual(PlaylistTargetKind.Library, target.Kind, location);
        return target.Path;
    }
}
