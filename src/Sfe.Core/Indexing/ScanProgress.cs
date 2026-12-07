using System.Collections.Concurrent;
using Otools.Net.Sfe.Core.Diagnostics;
using Otools.Net.Sfe.Core.FileTracking;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>Thread-safe counters updated while a scan runs.</summary>
public sealed class ScanProgress
{
    private int _directories;
    private int _queued;
    private int _files;
    private int _removed;
    private int _errors;
    private int _new;
    private readonly ConcurrentQueue<string> _newSamples = new();
    private readonly ConcurrentQueue<string> _droppedFolders = new();
    private readonly ConcurrentDictionary<string, FolderTally> _newByFolder = new();

    /// <summary>The most folders whose new files a scan tells (those with the most).</summary>
    public const int MaxNewFolders = 200;

    /// <summary>The most folders a scan counts new files of; files of folders beyond them are only counted.</summary>
    private const int MaxTalliedFolders = 5000;

    private sealed class FolderTally
    {
        private int _count;
        public readonly ConcurrentQueue<string> Names = new();

        public int Count => _count;

        public void Add(string name)
        {
            if (Interlocked.Increment(ref _count) <= NewFiles.MaxSamples)
                Names.Enqueue(name);
        }
    }

    /// <summary>The full path of a folder being scanned now; null when none.</summary>
    public string? CurrentDirectory { get; set; }

    /// <summary>Folders scanned.</summary>
    public int Directories => _directories;

    /// <summary>
    /// Folders found but not scanned yet. The total is unknown up front: folders are discovered level by level.
    /// </summary>
    public int Queued => _queued;

    /// <summary>Files written to the index (new, changed, or given what they lacked).</summary>
    public int Files => _files;

    /// <summary>Files and folders removed from the index because they no longer exist.</summary>
    public int Removed => _removed;

    /// <summary>Folders that couldn't be indexed (logged), and a relinking that failed.</summary>
    public int Errors => _errors;

    /// <summary>Missing files relinked after the scan; null until that pass ran.</summary>
    public RelinkPassResult? Relink { get; set; }

    /// <summary>Counts a folder scanned.</summary>
    public void AddDirectory()
    {
        Interlocked.Increment(ref _directories);
        SfeMeter.DirectoriesScanned.Add(1);
    }

    /// <summary>Counts <paramref name="count"/> folders found.</summary>
    public void AddQueued(int count) => Interlocked.Add(ref _queued, count);

    /// <summary>Counts a file written to the index.</summary>
    public void AddFile()
    {
        Interlocked.Increment(ref _files);
        SfeMeter.FilesIndexed.Add(1);
    }

    /// <summary>Files that entered the index during the scan (part of <see cref="Files"/>).</summary>
    public int New => _new;

    /// <summary>The new files found, as told once the scan has ended (the first few paths only).</summary>
    public NewFiles NewFiles => new(_new, [.. _newSamples]);

    /// <summary>The new files found, folder by folder: those with the most first.</summary>
    public IReadOnlyList<NewFolderFiles> NewFolders =>
        [
            .. _newByFolder
                .Select(f => new NewFolderFiles(f.Key, f.Value.Count, [.. f.Value.Names]))
                .OrderByDescending(f => f.Count)
                .Take(MaxNewFolders),
        ];

    /// <summary>Counts a file that entered the index, keeping its path among the first few, and its folder's.</summary>
    public void AddNew(string fullPath)
    {
        if (Interlocked.Increment(ref _new) <= NewFiles.MaxSamples)
            _newSamples.Enqueue(fullPath);
        if (Path.GetDirectoryName(fullPath) is not { } folder)
            return;
        var tally =
            _newByFolder.Count < MaxTalliedFolders
                ? _newByFolder.GetOrAdd(folder, _ => new FolderTally())
                : _newByFolder.GetValueOrDefault(folder);
        tally?.Add(Path.GetFileName(fullPath));
    }

    /// <summary>Counts <paramref name="count"/> rows removed from the index.</summary>
    public void AddRemoved(int count) => Interlocked.Add(ref _removed, count);

    /// <summary>
    /// The folders the scan found gone and dropped from the index (full paths; each with what was below it): their
    /// public shares end once the scan is over.
    /// </summary>
    public IReadOnlyCollection<string> DroppedFolders => _droppedFolders;

    /// <summary>Keeps a folder found gone and dropped from the index.</summary>
    public void AddDroppedFolder(string fullPath) => _droppedFolders.Enqueue(fullPath);

    /// <summary>Counts an error.</summary>
    public void AddError() => Interlocked.Increment(ref _errors);
}
