namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// Tells the change feeds of a space that files arrived through an account's drop links
/// (agents/docs/features/file-drop.md), at most once per <see cref="Delay"/> per account: the first file starts the
/// wait, the files arriving meanwhile join it. The feed then tells that account's pages, which take the news
/// (<see cref="DropNews"/>): one notification per link for all the files of the wait. Nothing is stored here; a
/// restart loses only the nudge, not the news.
/// </summary>
public sealed class DropArrivals(TimeProvider clock)
{
    /// <summary>How long the first file waits for others before the owner is told.</summary>
    public static readonly TimeSpan DefaultDelay = TimeSpan.FromMinutes(1);

    private readonly HashSet<int> _waiting = [];

    /// <summary>The wait before the owner is told (tests shorten it).</summary>
    public TimeSpan Delay { get; set; } = DefaultDelay;

    /// <summary>Raised with the owner's account once its wait ended (handlers only queue it).</summary>
    public event Action<int>? Arrived;

    /// <summary>A file arrived through a drop link of <paramref name="ownerId"/>.</summary>
    public void Tell(int ownerId)
    {
        lock (_waiting)
        {
            if (!_waiting.Add(ownerId))
                return;
        }
        _ = RaiseLaterAsync(ownerId);
    }

    private async Task RaiseLaterAsync(int ownerId)
    {
        await Task.Delay(Delay, clock);
        lock (_waiting)
            _waiting.Remove(ownerId);
        Arrived?.Invoke(ownerId);
    }
}
