namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>
/// The bits of <see cref="Data.FileEntry.HealthFlags"/>: what a scan found wrong with a file
/// (<see cref="FileHealthCheck"/>). Stored as an integer: a bit is never given another meaning.
/// </summary>
public static class FileHealthFlags
{
    /// <summary>Nothing found.</summary>
    public const int None = 0;

    /// <summary>The first bytes are not what the extension says (<c>health:badext</c>).</summary>
    public const int ExtensionMismatch = 1;

    /// <summary>A name Windows or another system refuses (<c>health:name</c>).</summary>
    public const int RefusedName = 2;
}
