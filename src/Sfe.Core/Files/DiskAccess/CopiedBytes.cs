namespace Otools.Net.Sfe.Core.Files.DiskAccess;

/// <summary>
/// The bytes a move has written so far when the system moves by copying (to another drive): the system's one call
/// says nothing until it ends, so the file being written is measured every <c>every</c> (half a second). A rename on
/// the same drive leaves the source gone at once: nothing is reported then. Given to
/// <see cref="FileTree.Move(string, string, bool, CopiedBytes?)"/>, which says which file it writes.
/// </summary>
public sealed class CopiedBytes : IDisposable
{
    private static readonly TimeSpan Every = TimeSpan.FromMilliseconds(500);

    private readonly string _source;
    private readonly Action<long> _report;
    private readonly Timer _timer;
    private readonly Lock _gate = new();
    private long _done;
    private string? _current;
    private bool _disposed;

    /// <param name="source">The item moved: while it is still there, the move is a copy.</param>
    /// <param name="report">The bytes written so far, each time they are measured (on a timer's thread).</param>
    /// <param name="every">How often; half a second when null.</param>
    public CopiedBytes(string source, Action<long> report, TimeSpan? every = null)
    {
        _source = source;
        _report = report;
        var period = every ?? Every;
        _timer = new Timer(_ => Measure(), null, period, period);
    }

    /// <summary>The bytes of the files finished so far.</summary>
    internal long Finished
    {
        get
        {
            lock (_gate)
                return _done;
        }
    }

    /// <summary>The file written now, its whole length counted with those finished.</summary>
    internal void Writing(string path)
    {
        lock (_gate)
            _current = path;
    }

    /// <summary>The file written is finished, <paramref name="length"/> bytes long.</summary>
    internal void Wrote(long length)
    {
        lock (_gate)
        {
            _done += length;
            _current = null;
        }
    }

    /// <summary>Measures what is written now (the timer's tick; tests call it themselves).</summary>
    internal void Measure()
    {
        long written;
        lock (_gate)
        {
            if (_disposed || !Path.Exists(_source))
                return;
            written = _done + LengthOf(_current);
        }
        if (written > 0)
            _report(written);
    }

    private static long LengthOf(string? path)
    {
        try
        {
            return path is not null && File.Exists(path) ? new FileInfo(path).Length : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
            _disposed = true;
        _timer.Dispose();
    }
}
