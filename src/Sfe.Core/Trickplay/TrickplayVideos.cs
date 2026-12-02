using System.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Trickplay;

/// <summary>The videos trickplay is made for: those of the configured folders, less the excluded ones.</summary>
/// <param name="paths">The library's root and folders.</param>
/// <param name="classifier">Tells videos by extension.</param>
/// <param name="browser">Lists the folders.</param>
/// <param name="options">The settings: folders, exclusions.</param>
/// <param name="logger">The service's: its log lines keep their category.</param>
public sealed class TrickplayVideos(
    LibraryPaths paths,
    MediaClassifier classifier,
    LibraryBrowser browser,
    IOptionsMonitor<SfeOptions> options,
    ILogger<TrickplayService> logger
)
{
    /// <summary>The file is a video.</summary>
    public bool IsVideo(FileInfo file) => classifier.Classify(file.Extension) == ItemKind.Video;

    /// <summary>
    /// Videos of the configured folders, skipping the folders and hidden items that scans skip and the folders
    /// excluded from trickplay.
    /// </summary>
    internal IEnumerable<FileInfo> Enumerate(TrickplayOptions settings, CancellationToken cancellationToken)
    {
        var ignored = new HashSet<string>(
            options.CurrentValue.Scan.IgnoredDirectories,
            StringComparer.OrdinalIgnoreCase
        );
        var exclusions = FolderExclusions.Of(options.CurrentValue);
        var roots = RootFolders(settings)
            .Where(f => !exclusions.IsExcluded(ExclusionKind.Trickplay, paths, f))
            .ToList();
        roots.Reverse();
        var pending = new Stack<string>(roots);
        while (pending.TryPop(out var folder))
        {
            cancellationToken.ThrowIfCancellationRequested();
            List<FileSystemInfo> entries;
            try
            {
                entries = [.. new DirectoryInfo(folder).EnumerateFileSystemInfos("*", browser.EnumerationOptions)];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                logger.LogDebug(ex, "Trickplay skips {Folder}", folder);
                continue;
            }

            // Sub-folders pushed in reverse so they are visited in name order, after this folder's videos.
            foreach (
                var child in entries
                    .OfType<DirectoryInfo>()
                    .Where(d =>
                        !ignored.Contains(d.Name) && !exclusions.IsExcluded(ExclusionKind.Trickplay, paths, d.FullName)
                    )
                    .OrderByDescending(d => d.Name, NaturalComparer.Instance)
            )
            {
                pending.Push(child.FullName);
            }

            foreach (var file in entries.OfType<FileInfo>().OrderBy(f => f.Name, NaturalComparer.Instance))
            {
                if (classifier.Classify(file.Extension) == ItemKind.Video)
                    yield return file;
            }
        }
    }

    /// <summary>The configured folders that exist, without those inside another one.</summary>
    private List<string> RootFolders(TrickplayOptions settings)
    {
        if (settings.Folders.Count == 0)
            return [Path.TrimEndingDirectorySeparator(paths.Root)];

        var folders = settings
            .Folders.Select(f => paths.TryResolve(f, out var full) ? full : null)
            .OfType<string>()
            .Where(Directory.Exists)
            .Distinct(LibraryPaths.PathComparer)
            .ToList();
        return
        [
            .. folders.Where(f =>
                !folders.Any(other => !LibraryPaths.PathComparer.Equals(f, other) && IsWithin(f, other))
            ),
        ];
    }

    internal bool IsInFolders(string source, TrickplayOptions settings) =>
        (
            settings.Folders.Count == 0
            || settings.Folders.Any(f => paths.TryResolve(f, out var folder) && IsWithin(source, folder))
        )
        && !FolderExclusions
            .Of(options.CurrentValue)
            .IsExcluded(ExclusionKind.Trickplay, paths, Path.GetDirectoryName(source)!);

    private static bool IsWithin(string path, string folder)
    {
        folder = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;
        return path.StartsWith(folder, LibraryPaths.PathComparison);
    }
}
