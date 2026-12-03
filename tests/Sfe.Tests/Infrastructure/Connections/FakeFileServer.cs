using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.FileServers;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// A file server in memory answering as an SFTP server does (<see cref="IFileServerSession"/>): absolute paths, the
/// account's home <see cref="Home"/>, a rename refused onto anything there, a folder deleted only when empty, links
/// (<see cref="Link"/>) followed when read and deleted as links. <see cref="Failures"/> throws for a path;
/// <see cref="Calls"/> keeps what was asked. <see cref="FakeSftp"/>'s sessions are <see cref="FakeFileServerSession"/>s
/// over it, which lose their connection when told (<see cref="DropBefore"/>).
/// </summary>
public sealed class FakeFileServer : IFileServerSession
{
    public const string HomeFolder = "/home/ann";

    private readonly object _lock = new();
    private readonly SortedDictionary<string, Node> _nodes = new(StringComparer.Ordinal)
    {
        ["/"] = Node.Folder(),
        ["/home"] = Node.Folder(),
        [HomeFolder] = Node.Folder(),
    };

    private readonly List<(string Call, bool After)> _drops = [];
    private readonly Queue<long> _readDrops = new();

    public string Home => HomeFolder;

    /// <summary>The server itself never closes; its sessions (<see cref="FakeFileServerSession"/>) do.</summary>
    public bool IsOpen => true;

    /// <summary>The next call named <paramref name="call"/> (<c>list</c>, <c>rename</c>…) of a
    /// <see cref="FakeFileServerSession"/> loses its connection before it is done.</summary>
    public void DropBefore(string call)
    {
        lock (_lock)
            _drops.Add((call, false));
    }

    /// <summary>The next call named <paramref name="call"/> is done, then its connection lost: no answer.</summary>
    public void DropAfter(string call)
    {
        lock (_lock)
            _drops.Add((call, true));
    }

    /// <summary>The next file read of a session loses its connection after <paramref name="bytes"/>.</summary>
    public void DropReadAfter(long bytes)
    {
        lock (_lock)
            _readDrops.Enqueue(bytes);
    }

    internal bool TakeDrop(string call, bool after)
    {
        lock (_lock)
            return _drops.Remove((call, after));
    }

    internal long? TakeReadDrop()
    {
        lock (_lock)
            return _readDrops.TryDequeue(out var bytes) ? bytes : null;
    }

    public List<string> Calls { get; } = [];

    /// <summary>Errors to throw by absolute path, whatever is asked of it.</summary>
    public Dictionary<string, RemoteErrorKind> Failures { get; } = [];

    /// <summary>The space told; none when null.</summary>
    public RemoteSpace? Space { get; set; }

    /// <summary>Sessions disposed (closed by the storage).</summary>
    public int Disposed { get; private set; }

    /// <summary>A file (its folders made), dated 2026-01-02 unless told.</summary>
    public void File(string path, string content = "", DateTime? modified = null)
    {
        Folder(Parent(path));
        lock (_lock)
            _nodes[path] = new Node(Encoding.UTF8.GetBytes(content), modified ?? new DateTime(2026, 1, 2, 3, 4, 5));
    }

    /// <summary>A folder, with those above it.</summary>
    public void Folder(string path)
    {
        lock (_lock)
        {
            for (var at = path; at != "/" && !_nodes.ContainsKey(at); at = Parent(at))
                _nodes[at] = Node.Folder();
        }
    }

    /// <summary>A link at <paramref name="path"/> to <paramref name="target"/> (absolute; it may be missing).</summary>
    public void Link(string path, string target)
    {
        lock (_lock)
            _nodes[path] = new Node(null, null, target);
    }

    public bool Has(string path)
    {
        lock (_lock)
            return _nodes.ContainsKey(path);
    }

    public string? Text(string path)
    {
        lock (_lock)
            return _nodes.GetValueOrDefault(path)?.Content is { } bytes ? Encoding.UTF8.GetString(bytes) : null;
    }

    public DateTime? ModifiedOf(string path)
    {
        lock (_lock)
            return _nodes.GetValueOrDefault(path)?.Modified;
    }

    /// <summary>The paths below <paramref name="folder"/> (absolute), in order.</summary>
    public IReadOnlyList<string> Below(string folder)
    {
        lock (_lock)
            return [.. _nodes.Keys.Where(k => k.StartsWith(folder + "/", StringComparison.Ordinal))];
    }

    public Task<IReadOnlyList<FileServerEntry>> ListAsync(string folder, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Ask("list", folder);
            if (Resolve(folder) is not { IsFolder: true } found)
                throw Missing();
            var children = _nodes
                .Where(n => Parent(n.Key) == found.Path && n.Key != "/")
                .Select(n => EntryOf(n.Key))
                .OfType<FileServerEntry>();
            return Task.FromResult<IReadOnlyList<FileServerEntry>>([.. children]);
        }
    }

    public Task<FileServerEntry?> GetAsync(string path, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Ask("get", path);
            return Task.FromResult(EntryOf(path));
        }
    }

    public Task<Stream> OpenReadAsync(string path, long offset, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Ask("read", path);
            if (Resolve(path) is not { IsFolder: false } file)
                throw Missing();
            var bytes = _nodes[file.Path].Content!;
            return Task.FromResult<Stream>(new MemoryStream(bytes[(int)Math.Min(offset, bytes.Length)..]));
        }
    }

    public Task<Stream> OpenWriteAsync(string path, long offset, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Ask("write", path);
            if (!_nodes.ContainsKey(Parent(path)))
                throw Missing();
            if (offset == 0)
                _nodes[path] = new Node([], DateTime.UtcNow);
            else if (_nodes.GetValueOrDefault(path) is not { Content.Length: var held } || held < offset)
                throw new RemoteStorageException(RemoteErrorKind.Refused, "Not that far.");
        }
        return Task.FromResult<Stream>(new Writer(this, path, offset));
    }

    public Task CreateFolderAsync(string path, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Ask("mkdir", path);
            if (_nodes.ContainsKey(path))
                throw new RemoteStorageException(RemoteErrorKind.Refused, "Failure");
            if (!_nodes.ContainsKey(Parent(path)))
                throw Missing();
            _nodes[path] = Node.Folder();
        }
        return Task.CompletedTask;
    }

    public Task RenameAsync(string from, string to, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Ask("rename", from);
            if (!_nodes.ContainsKey(from) || !_nodes.ContainsKey(Parent(to)))
                throw Missing();
            if (_nodes.ContainsKey(to) && !string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
                throw new RemoteStorageException(RemoteErrorKind.Refused, "Failure");
            foreach (
                var key in _nodes
                    .Keys.Where(k => k == from || k.StartsWith(from + "/", StringComparison.Ordinal))
                    .ToList()
            )
            {
                var node = _nodes[key];
                _nodes.Remove(key);
                _nodes[to + key[from.Length..]] = node;
            }
        }
        return Task.CompletedTask;
    }

    public Task DeleteFileAsync(string path, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Ask("rm", path);
            if (!_nodes.TryGetValue(path, out var node))
                throw Missing();
            if (node.IsFolder)
                throw new RemoteStorageException(RemoteErrorKind.Refused, "Failure");
            _nodes.Remove(path);
        }
        return Task.CompletedTask;
    }

    public Task DeleteFolderAsync(string path, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Ask("rmdir", path);
            if (!_nodes.TryGetValue(path, out var node) || !node.IsFolder)
                throw Missing();
            if (_nodes.Keys.Any(k => Parent(k) == path && k != "/"))
                throw new RemoteStorageException(RemoteErrorKind.Refused, "Failure");
            _nodes.Remove(path);
        }
        return Task.CompletedTask;
    }

    public Task SetModifiedAsync(string path, DateTime modified, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Ask("date", path);
            _nodes[path] = _nodes[path] with { Modified = modified };
        }
        return Task.CompletedTask;
    }

    public Task<RemoteSpace?> SpaceAsync(string path, CancellationToken cancellationToken) => Task.FromResult(Space);

    public ValueTask DisposeAsync()
    {
        Disposed++;
        return ValueTask.CompletedTask;
    }

    public static string Parent(string path) => path.LastIndexOf('/') is var slash and > 0 ? path[..slash] : "/";

    private void Ask(string call, string path)
    {
        Calls.Add($"{call} {path}");
        if (Failures.TryGetValue(path, out var kind))
            throw new RemoteStorageException(kind, $"Failing {path}.");
    }

    /// <summary>What is at a path, a link followed (null when broken), as an entry named as the path.</summary>
    private FileServerEntry? EntryOf(string path)
    {
        if (!_nodes.TryGetValue(path, out var node) || Resolve(path) is not { } found)
            return null;
        var target = _nodes[found.Path];
        var name = path == "/" ? "/" : path[(path.LastIndexOf('/') + 1)..];
        return new FileServerEntry(
            name,
            target.IsFolder,
            target.Content?.LongLength,
            target.Modified,
            node.Link is not null
        );
    }

    private (string Path, bool IsFolder)? Resolve(string path)
    {
        for (var hops = 0; hops < 8 && _nodes.TryGetValue(path, out var node); hops++)
        {
            if (node.Link is null)
                return (path, node.IsFolder);
            path = node.Link;
        }
        return null;
    }

    private static RemoteStorageException Missing() =>
        new(RemoteErrorKind.NotFound, "No such file or folder on the SFTP server.");

    private void Write(string path, long offset, byte[] written)
    {
        lock (_lock)
        {
            var held = _nodes[path].Content!;
            var bytes = new byte[Math.Max(held.Length, offset + written.Length)];
            held.CopyTo(bytes, 0);
            written.CopyTo(bytes, offset);
            _nodes[path] = new Node(bytes, DateTime.UtcNow);
        }
    }

    private sealed record Node(byte[]? Content, DateTime? Modified, string? Link = null)
    {
        public bool IsFolder => Content is null && Link is null;

        public static Node Folder() => new(null, new DateTime(2026, 1, 1));
    }

    /// <summary>Bytes written land in the file when the stream is disposed.</summary>
    private sealed class Writer(FakeFileServer server, string path, long offset) : MemoryStream
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                server.Write(path, offset, ToArray());
            base.Dispose(disposing);
        }
    }
}
