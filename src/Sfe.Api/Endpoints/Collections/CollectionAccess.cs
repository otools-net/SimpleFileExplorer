using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Collections;

/// <summary>
/// Who may see and change a collection, and how the routes show one: the owner, or anyone in the space when it is
/// shared, sees it; its owner alone changes it.
/// </summary>
internal static class CollectionAccess
{
    /// <summary>The collection when the asker sees it; null otherwise (answered as not found).</summary>
    public static async Task<CollectionInfo?> SeenAsync(
        CollectionStore store,
        AccessState state,
        int id,
        CancellationToken cancellationToken
    ) => await store.GetAsync(id, cancellationToken) is { } c && c.IsSeenBy(state.User?.Id) ? c : null;

    /// <summary>
    /// The collection when the asker owns it; else a 404 (one it doesn't see) or a 403 (one shared with it).
    /// </summary>
    public static async Task<(CollectionInfo? Collection, IResult? Refusal)> OwnedAsync(
        CollectionStore store,
        AccessState state,
        int id,
        CancellationToken cancellationToken
    )
    {
        if (await SeenAsync(store, state, id, cancellationToken) is not { } collection)
            return (null, TypedResults.NotFound());
        return collection.OwnerId == state.User?.Id ? (collection, null) : (null, TypedResults.Forbid());
    }

    /// <summary>A name trimmed, or null when it is empty or too long.</summary>
    public static string? ValidName(string? name) =>
        name?.Trim() is { Length: > 0 and <= Collection.MaxNameLength } trimmed ? trimmed : null;

    public static ValidationProblem BadName() =>
        Problem("name", $"Give the collection a name of 1 to {Collection.MaxNameLength} characters.");

    public static ValidationProblem TooManyCollections() =>
        Problem(
            "name",
            $"You already have {CollectionLimits.MaxPerAccount} collections, which is the most an account may have. "
                + "Delete a collection that you no longer need first."
        );

    public static ValidationProblem Full() =>
        Problem(
            "paths",
            $"A collection can hold at most {CollectionLimits.MaxItems:N0} files. Take some files out of it first."
        );

    public static ValidationProblem Problem(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    /// <summary>
    /// The full paths of the asker's <paramref name="requested"/> files that it sees, each once; files it doesn't see
    /// and paths that aren't the library's are left out.
    /// </summary>
    public static List<string> SeenFullPaths(AccessState state, LibraryPaths paths, IEnumerable<string?> requested) =>
        [
            .. requested
                .OfType<string>()
                .Where(path => state.Sees(paths, path))
                .Select(path => paths.TryResolve(path, out var full) ? full : null)
                .OfType<string>()
                .Distinct(LibraryPaths.PathComparer),
        ];

    /// <summary>The collection as the asker sees it; <paramref name="cover"/> is the full path shown.</summary>
    public static CollectionView View(
        CollectionInfo collection,
        AccessState state,
        LibraryPaths paths,
        IReadOnlyDictionary<int, string> owners,
        string? cover
    ) =>
        new(
            collection.Id,
            collection.Name,
            collection.OwnerId == state.User?.Id,
            owners.GetValueOrDefault(collection.OwnerId),
            collection.Shared,
            cover is not null && paths.ToRelative(cover) is { } shown && state.Sees(paths, shown) ? shown : null,
            collection.CoverFileId is not null,
            DateTime.SpecifyKind(collection.CreatedAt, DateTimeKind.Utc),
            DateTime.SpecifyKind(collection.UpdatedAt, DateTimeKind.Utc)
        );
}
