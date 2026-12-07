using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// What is at a path of a bucket, and where a new item goes. S3 has keys, not folders: a file is an object, a folder
/// is a prefix with objects under it (or only its marker, an empty object whose key ends in <c>/</c>, as SFE and
/// other tools make them). Finding an item is a <c>HEAD</c>, then a listing of one key for a folder.
/// </summary>
internal sealed class S3Places(S3Objects objects)
{
    /// <summary>The most pages of names read to find a free one (<see cref="RemoteConflict.KeepBoth"/>).</summary>
    private const int MaxNamePages = 5;

    /// <summary>The item at <paramref name="full"/> (from the bucket's top); null when nothing is there.</summary>
    public async Task<S3Entry?> EntryAsync(string full, CancellationToken cancellationToken)
    {
        if (full.Length == 0)
            return new S3Entry("", true);
        if (await objects.HeadAsync(full, cancellationToken) is { } file)
            return new S3Entry(full, false, file.Size, file.Modified);
        return await S3Listings.AnyAsync(objects.Api, S3Entry.PrefixOf(full), cancellationToken)
            ? new S3Entry(full, true)
            : null;
    }

    /// <summary>
    /// The folder at <paramref name="full"/>, there for an item to go in: <see cref="RemoteErrorKind.NotFound"/>
    /// otherwise (S3 would take the key, but the folder would appear from nowhere).
    /// </summary>
    public async Task CheckFolderAsync(string full, CancellationToken cancellationToken)
    {
        if (await EntryAsync(full, cancellationToken) is not { IsFolder: true })
            throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such folder in the S3 storage.");
    }

    /// <summary>
    /// Where an item goes by the choice for a name taken there: <see cref="RemoteErrorKind.Exists"/>, the next free
    /// name (<c>a (2).txt</c>), or over the file there (never a folder, nor a folder over anything).
    /// </summary>
    public async Task<string> PlaceAsync(
        string full,
        RemoteConflict conflict,
        bool isFolder,
        CancellationToken cancellationToken
    )
    {
        if (await EntryAsync(full, cancellationToken) is not { } existing)
            return full;
        if (conflict == RemoteConflict.Replace && !isFolder && !existing.IsFolder)
            return full;
        var name = RemotePaths.NameOf(full);
        if (conflict != RemoteConflict.KeepBoth)
            throw new RemoteStorageException(RemoteErrorKind.Exists, $"“{name}” is already there.");

        var taken = await NamesStartingAsync(
            RemotePaths.Parent(full),
            FileNames.KeepBothNames(name, isFolder).First(),
            cancellationToken
        );
        var free = FileNames.KeepBothNames(name, isFolder).FirstOrDefault(n => !taken.Contains(n))
            ?? throw new RemoteStorageException(RemoteErrorKind.Exists, $"No free name for “{name}”.");
        return RemotePaths.Combine(RemotePaths.Parent(full), free);
    }

    /// <summary>
    /// The names in <paramref name="folder"/> sharing the start of <paramref name="candidate"/> up to its number's
    /// <c>(</c>: those a numbered name could meet, read in a few pages at most instead of the whole folder.
    /// </summary>
    private async Task<HashSet<string>> NamesStartingAsync(
        string folder,
        string candidate,
        CancellationToken cancellationToken
    )
    {
        var prefix = S3Entry.PrefixOf(folder);
        var start = prefix + candidate[..(candidate.LastIndexOf(" (", StringComparison.Ordinal) + 2)];
        var names = new HashSet<string>(StringComparer.Ordinal);
        string? token = null;
        for (var page = 0; page < MaxNamePages; page++)
        {
            var listed = await S3Listings.ListAsync(objects.Api, start, true, token, cancellationToken);
            names.UnionWith(listed.Objects.Select(o => o.Key[prefix.Length..]));
            names.UnionWith(listed.Prefixes.Select(p => p[prefix.Length..].TrimEnd('/')));
            if ((token = listed.Next) is null)
                return names;
        }
        throw new RemoteStorageException(RemoteErrorKind.Exists, "No free name was found in that folder.");
    }
}
