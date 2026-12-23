namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The locks and ETags a WebDAV request meets in its space: whether a list of its <c>If</c> header holds, the lock
/// tokens it submits, and the locks on what it changes (<see cref="DavLockCheck"/>).
/// </summary>
internal sealed class DavLockState(DavRequest request)
{
    /// <summary>
    /// The token no lock ever has (RFC 4918, §10.4.8): <c>(Not &lt;DAV:no-lock&gt;)</c> always holds.
    /// </summary>
    public const string NoLock = "DAV:no-lock";

    private readonly DavLocks _locks = request.Context.RequestServices.GetRequiredService<DavLocks>();

    private int Space => request.Space.Tenant.Id;

    /// <summary>
    /// Every condition of <paramref name="list"/> holds for its resource: a lock token is one of the locks on it,
    /// an ETag is its ETag (weak comparison). A tag naming no address of this space holds nothing.
    /// </summary>
    public bool Holds(DavIfList list)
    {
        if (SegmentsOf(list) is not { } segments)
            return false;
        var locks = _locks.Covering(Space, DavLockPaths.Of(segments));
        var etag = new Lazy<string?>(() => ETagOf(segments));
        return list.Conditions.All(condition =>
            condition.Not
            != (
                condition.LockToken is { } token
                    ? locks.Any(held => held.Token == token)
                    : etag.Value is { } current && Weak(current) == Weak(condition.ETag!)
            )
        );
    }

    /// <summary>
    /// The lock tokens the request submits: those its <c>If</c> header names (not after <c>Not</c>) of locks that
    /// the request's own account holds. Another account's token counts for nothing.
    /// </summary>
    public HashSet<string> Submitted(IReadOnlyList<DavIfList> lists)
    {
        var account = request.Space.State.User?.Id;
        return
        [
            .. lists
                .SelectMany(list => list.Conditions)
                .Where(condition => !condition.Not && condition.LockToken is not null)
                .Select(condition => condition.LockToken!)
                .Where(token => _locks.Find(Space, token)?.Holder.Account == account),
        ];
    }

    /// <summary>The locks on an item whose content or properties change.</summary>
    public IEnumerable<DavLock> Content(string path) => _locks.Covering(Space, path);

    /// <summary>The locks on an item added or removed: its own, and its folder's (whose members change).</summary>
    public IEnumerable<DavLock> Member(string path)
    {
        var parent = DavLockPaths.Parent(path);
        var folder = _locks
            .Covering(Space, parent)
            .Where(held => !held.Scope.Infinite && DavLockPaths.Comparer.Equals(held.Path, parent));
        return Content(path).Concat(folder);
    }

    /// <summary>
    /// The locks on an item removed or replaced: as <see cref="Member"/>, and those of items below it.
    /// </summary>
    public IEnumerable<DavLock> Removed(string path) => Member(path).Concat(_locks.Below(Space, path));

    /// <summary>Something the request sees is at <paramref name="segments"/>.</summary>
    public bool Exists(IReadOnlyList<string> segments) =>
        DavPlaces.Find(request.Space, segments, request.Services.ServerFiles) is not null;

    /// <summary>The href of the item <paramref name="held"/> locks.</summary>
    public static string RootHref(DavRequest request, DavLock held)
    {
        var segments = held.Path.Length == 0 ? [] : held.Path.Split('/');
        var place = DavPlaces.Find(request.Space, segments, request.Services.ServerFiles);
        return request.Href(segments, place?.IsFolder ?? false);
    }

    private IReadOnlyList<string>? SegmentsOf(DavIfList list) =>
        list.Resource is { } tag
            ? DavDestination.Resolve(request.Context, tag, request.Space.Tenant.Slug).Segments
            : request.Segments;

    private string? ETagOf(IReadOnlyList<string> segments) =>
        DavPlaces.Find(request.Space, segments, request.Services.ServerFiles)?.Info is FileInfo file
            ? DavEntry.ETagOf(file)
            : null;

    private static string Weak(string etag) => etag.StartsWith("W/", StringComparison.Ordinal) ? etag[2..] : etag;
}
