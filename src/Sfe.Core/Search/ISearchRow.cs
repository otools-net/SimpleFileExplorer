namespace Otools.Net.Sfe.Core.Search;

/// <summary>A search result as read from an index, with what the cursor of the next page is made of.</summary>
public interface ISearchRow
{
    /// <summary>The key (<see cref="ISearchableFile{TSelf}.FullName"/>).</summary>
    string FullName { get; }

    /// <summary>The name as the name sort orders it (<see cref="ISearchableFile{TSelf}.SortName"/>).</summary>
    string? SortName { get; }

    /// <summary>The extension with its dot (type sort).</summary>
    string Extension { get; }

    /// <summary>The size in bytes (size sort).</summary>
    long Size { get; }

    /// <summary>When the file was last changed (date sort).</summary>
    DateTime LastWriteTime { get; }

    /// <summary>The length in seconds; null when not known (duration sort).</summary>
    double? Duration { get; }

    /// <summary>Width × height; null when not known (resolution sort).</summary>
    long? Pixels { get; }

    /// <summary>The stars of its rating; null when it has none (rating sort).</summary>
    int? Rating { get; }

    /// <summary>When it was taken, on the camera's clock; null when not known (date taken sort).</summary>
    DateTime? TakenAt { get; }

    /// <summary>Who performs an audio file's music; null when not known (artist sort).</summary>
    string? Artist { get; }
}
