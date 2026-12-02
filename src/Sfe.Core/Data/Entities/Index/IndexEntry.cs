namespace Otools.Net.Sfe.Core.Data;

/// <summary>Common columns of indexed directories and files.</summary>
public abstract class IndexEntry
{
    /// <summary>The row's id.</summary>
    public int Id { get; set; }

    /// <summary>Absolute physical path.</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>Directory name, or file name without extension.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Last change, as the disk tells it (local time).</summary>
    public DateTime LastWriteTime { get; set; }

    /// <summary>Last read, as the disk tells it (local time).</summary>
    public DateTime LastAccessTime { get; set; }

    /// <summary>Creation, as the disk tells it (local time).</summary>
    public DateTime CreationTime { get; set; }

    /// <summary>When the row was first written (local time).</summary>
    public DateTime RegisterTime { get; set; } = DateTime.Now;

    /// <inheritdoc/>
    public override string ToString() => FullName;
}
