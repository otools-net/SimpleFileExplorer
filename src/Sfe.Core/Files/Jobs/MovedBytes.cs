using Otools.Net.Sfe.Core.Files.DiskAccess;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// The bytes of one item a move job copies to another drive, added to the job's
/// (agents/docs/features/move-and-copy.md): counted from the first bytes seen written (<see cref="CopiedBytes"/>), when
/// the item's size joins the job's total, so a rename on the same drive adds neither. The panel then shows the bytes
/// moving instead of "0 of 1".
/// </summary>
internal sealed class MovedBytes : IDisposable
{
    private readonly JobRun _job;
    private readonly string _source;
    private readonly Lock _gate = new();
    private readonly CopiedBytes _copied;
    private long _size = -1;
    private long _counted;

    public MovedBytes(JobRun job, string source, TimeSpan? every = null)
    {
        _job = job;
        _source = source;
        _copied = new CopiedBytes(source, Written, every);
    }

    /// <summary>What <see cref="FileTree.Move(string, string, bool, CopiedBytes?)"/> measures the copy with.</summary>
    public CopiedBytes Copied => _copied;

    /// <summary>
    /// The item is moved: a copy seen running counts whole (its last bytes came after the last look).
    /// </summary>
    public void Finished()
    {
        _copied.Dispose();
        lock (_gate)
            Count(_size);
    }

    public void Dispose() => _copied.Dispose();

    private void Written(long bytes)
    {
        lock (_gate)
        {
            if (_size < 0)
            {
                _size = JobPaths.SizeOf(_source);
                _job.BytesTotal += _size;
            }
            Count(Math.Min(bytes, _size));
        }
    }

    private void Count(long upTo)
    {
        if (upTo <= _counted)
            return;
        _job.AddBytes(upTo - _counted);
        _counted = upTo;
    }
}
