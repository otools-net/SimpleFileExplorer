using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing.Music;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>The music tags of the audio files a scan writes (agents/docs/features/music-tags.md).</summary>
public sealed partial class DirectoryIndexer
{
    /// <summary>The file is an audio file, whose tags may say what music it holds.</summary>
    private bool ReadsMusicTags(FileInfo file) => MusicTagsReader.Reads(classifier.Classify(file.Extension));

    /// <summary>Reads the file's music tags into its entry.</summary>
    private void CopyMusicTags(FileInfo file, FileEntry entry) =>
        MusicTagsColumns.Write(entry, dimensions.Music.Read(file.FullName));
}
