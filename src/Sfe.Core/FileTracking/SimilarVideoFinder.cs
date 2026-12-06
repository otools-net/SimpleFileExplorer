using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// Videos with the same pictures but other bytes: copies at another resolution, bitrate or codec, or trimmed, that
/// <see cref="DuplicateFinder"/> can't see. Compares the <see cref="VideoFingerprint"/>s of the indexed videos (made
/// with their trickplay) with <see cref="VideoMatcher"/>.
/// </summary>
/// <remarks>
/// A comparison reads one fingerprint per indexed video, so it runs in the background on request (like a scan) and
/// its groups are kept in memory until the next one: pages are cut from them (<see cref="SimilarComparison"/>).
/// </remarks>
public sealed partial class SimilarVideoFinder(
    SimilarComparisonServices services,
    TrickplayService trickplay,
    ILogger<SimilarVideoFinder> logger
) : SimilarComparison(services, BackgroundTaskKind.SimilarVideos, "videos", logger)
{
    /// <summary>Under this, videos of one recording or of a still scene start to look alike.</summary>
    public const int LowestMinimumPercent = 50;

    private const int ReadParallelism = 4;

    /// <summary>Compares the indexed videos and keeps their groups for the pages.</summary>
    /// <returns>The summary of the run.</returns>
    private protected override async Task<string> CompareAsync(int run, CancellationToken cancellationToken)
    {
        var settings = Services.Options.CurrentValue;
        var minimumPercent = Math.Clamp(settings.FileTracking.SimilarVideos.MinimumPercent, LowestMinimumPercent, 100);
        var videos = await LoadVideosAsync(settings, cancellationToken);
        SetTotal(videos.Count);

        var fingerprints = ReadFingerprints(videos, cancellationToken);
        var groups = SimilarVideoGroups.Find(videos, fingerprints, minimumPercent, out var compared, cancellationToken);
        Publish(new Snapshot(run, groups, videos.Count, compared, minimumPercent));
        Logger.LogInformation(
            "Comparison of the videos finished: {Compared} of {Videos} videos compared, "
                + "{Groups} groups of similar videos",
            compared,
            videos.Count,
            groups.Count
        );
        return $"{compared:N0} of {videos.Count:N0} videos compared, {groups.Count:N0} groups of similar videos";
    }

    /// <summary>The indexed videos; rows of another root (the setting changed) are left out.</summary>
    private async Task<List<(int Id, string FullName, long Size)>> LoadVideosAsync(
        SfeOptions settings,
        CancellationToken cancellationToken
    )
    {
        await using var db = await Services.DbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db
            .Files.AsNoTracking()
            .Where(SearchPredicateBuilder.HasExtension<FileEntry>(settings.FileTypes.Videos))
            .Select(f => new
            {
                f.Id,
                f.FullName,
                f.Size,
            })
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.Where(r => Services.Paths.ToRelative(r.FullName) is not null)
                .Select(r => (r.Id, r.FullName, r.Size)),
        ];
    }

    /// <summary>The fingerprint of each video, null where it has none; counts them in the status.</summary>
    private VideoFingerprint?[] ReadFingerprints(
        List<(int Id, string FullName, long Size)> videos,
        CancellationToken cancellationToken
    )
    {
        var fingerprints = new VideoFingerprint?[videos.Count];
        Parallel.For(
            0,
            videos.Count,
            new ParallelOptions { MaxDegreeOfParallelism = ReadParallelism, CancellationToken = cancellationToken },
            i =>
            {
                fingerprints[i] = trickplay.GetFingerprint(videos[i].FullName);
                CountChecked();
            }
        );
        return fingerprints;
    }
}
