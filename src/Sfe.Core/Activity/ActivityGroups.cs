using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Activity;

/// <summary>
/// The lines of the activity still open to grouping: what the same person does of the same kind in the same folder
/// (from the same folder, with the same tag) goes into one line while each comes within <paramref name="window"/> of
/// the line's last. Kept in memory by <see cref="ActivityWriter"/> (a restart starts new lines); not thread-safe.
/// </summary>
internal sealed class ActivityGroups(TimeSpan window)
{
    /// <summary>The most lines kept open; the oldest are closed first.</summary>
    public const int MaxOpen = 1000;

    private readonly Dictionary<GroupKey, ActivityEntry> _open = [];

    private readonly record struct GroupKey(
        ActivityKind Kind,
        ActivityActor Actor,
        int? ActorId,
        string Folder,
        string? From,
        string? Tag,
        bool Folders
    );

    /// <summary>
    /// The line <paramref name="news"/> goes into: an open one, grown, or a new one (its <c>Id</c> still 0).
    /// </summary>
    public ActivityEntry Add(ActivityNews news)
    {
        var (actor, actorId) = ActorOf(news);
        var key = new GroupKey(
            news.Kind,
            actor,
            actorId,
            news.Folder,
            news.From,
            news.Kind == ActivityKind.Tagged ? news.Detail : null,
            news.Folders
        );
        if (_open.TryGetValue(key, out var open) && news.At - open.At <= window)
        {
            open.Count += news.Count;
            open.Names = ActivityNames.Merge(open.Names, news.Names);
            if (news.At > open.At)
                open.At = news.At;
            return open;
        }

        Close(news.At);
        var row = new ActivityEntry
        {
            Kind = news.Kind,
            Folder = news.Folder,
            FromFolder = news.From,
            Actor = actor,
            ActorId = actorId,
            Count = news.Count,
            Folders = news.Folders,
            Names = ActivityNames.Merge(null, news.Names),
            Detail = Detail(news.Detail),
            At = news.At,
        };
        _open[key] = row;
        return row;
    }

    /// <summary>No line is open any more: the next news starts new ones (after a failed write).</summary>
    public void Clear() => _open.Clear();

    /// <summary>The line is closed (it is gone from the table).</summary>
    public void Close(ActivityEntry row)
    {
        foreach (var (key, open) in _open.Where(o => ReferenceEquals(o.Value, row)).ToList())
            _open.Remove(key);
    }

    /// <summary>The lines whose time has passed closed, and the oldest when too many are open.</summary>
    private void Close(DateTime now)
    {
        foreach (var key in _open.Where(o => now - o.Value.At > window).Select(o => o.Key).ToList())
            _open.Remove(key);
        if (_open.Count < MaxOpen)
            return;
        foreach (var key in _open.OrderBy(o => o.Value.At).Take(_open.Count - MaxOpen + 1).Select(o => o.Key).ToList())
            _open.Remove(key);
    }

    private static (ActivityActor Actor, int? Id) ActorOf(ActivityNews news) =>
        news.Actor switch
        {
            null => (ActivityActor.None, null),
            { AccountId: { } id } => (ActivityActor.Account, id),
            _ => (ActivityActor.Visitor, null),
        };

    private static string? Detail(string? detail) =>
        detail is null || detail.Length <= ActivityEntry.MaxDetailLength
            ? detail
            : detail[..ActivityEntry.MaxDetailLength];
}
