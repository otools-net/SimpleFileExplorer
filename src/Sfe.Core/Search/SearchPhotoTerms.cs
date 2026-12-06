using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using static Otools.Net.Sfe.Core.Search.SearchPredicateBuilder;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// The predicates of the photo details terms (<see cref="PhotoFilter"/>) on the library's files. A file whose details
/// don't say (not a picture nor a video, not read yet, nothing in the file) never matches a term, as unknown durations
/// don't; its negation finds it. A connection's files have no details: none matches
/// (<see cref="RemoteFile.PhotoDetail"/>).
/// </summary>
internal static class SearchPhotoTerms
{
    public static Expression<Func<FileEntry, bool>> Of(PhotoFilter filter) =>
        filter.Term switch
        {
            PhotoTerm.Taken => Taken(filter.Taken!),
            PhotoTerm.Camera => Camera(filter.Camera),
            PhotoTerm.Iso => Iso(filter.Comparison, filter.Iso),
            _ => filter.Located ? f => f.Latitude != null : f => f.Latitude == null,
        };

    /// <summary>
    /// The date taken in the period (the camera's clock against dates typed: no zone), on
    /// <c>IX_Files_TakenAt</c>.
    /// </summary>
    private static Expression<Func<FileEntry, bool>> Taken(TakenPeriod period)
    {
        var (from, until) = period;
        if (from is { } start && until is { } end)
            return f => f.TakenAt >= start && f.TakenAt < end;
        if (from is { } after)
            return f => f.TakenAt >= after;
        var before = until!.Value;
        return f => f.TakenAt != null && f.TakenAt < before;
    }

    /// <summary>
    /// The text in the make or the model (without case, as the columns compare), or across both when it holds a
    /// space ("Apple iPhone" for Apple's "iPhone 13"). No index helps a <c>%text%</c>, as with names.
    /// </summary>
    private static Expression<Func<FileEntry, bool>> Camera(string text)
    {
        var pattern = "%" + EscapeLike(text) + "%";
        // Each LIKE beside its column's "!= null": a NULL column must give false, not NULL, for "-camera:" to find it.
        Expression<Func<FileEntry, bool>> either = f =>
            f.CameraMake != null && EF.Functions.Like(f.CameraMake, pattern, LikeEscape)
            || f.CameraModel != null && EF.Functions.Like(f.CameraModel, pattern, LikeEscape);
        if (!text.Contains(' '))
            return either;

        Expression<Func<FileEntry, bool>> both = f =>
            f.CameraMake != null
            && f.CameraModel != null
            && EF.Functions.Like(f.CameraMake + " " + f.CameraModel, pattern, LikeEscape);
        return Or(either, both);
    }

    private static Expression<Func<FileEntry, bool>> Iso(SizeComparison comparison, int iso) =>
        comparison switch
        {
            SizeComparison.LessThan => f => f.Iso != null && f.Iso < iso,
            SizeComparison.LessThanOrEqual => f => f.Iso != null && f.Iso <= iso,
            SizeComparison.GreaterThan => f => f.Iso > iso,
            SizeComparison.GreaterThanOrEqual => f => f.Iso >= iso,
            _ => f => f.Iso == iso,
        };
}
