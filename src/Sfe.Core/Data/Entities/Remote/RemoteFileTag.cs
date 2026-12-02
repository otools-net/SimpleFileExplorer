namespace Otools.Net.Sfe.Core.Data;

/// <summary>A tag of the library on a file of a connection (<see cref="RemoteFile"/>).</summary>
public sealed class RemoteFileTag
{
    /// <summary>The file.</summary>
    public long FileId { get; set; }

    /// <summary>The file.</summary>
    public RemoteFile? File { get; set; }

    /// <summary>The tag.</summary>
    public int TagId { get; set; }

    /// <summary>The tag.</summary>
    public Tag? Tag { get; set; }
}
