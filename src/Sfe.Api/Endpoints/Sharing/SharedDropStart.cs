namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>A file a guest starts sending through a drop link.</summary>
public sealed record SharedDropStart
{
    /// <summary>The file's name (one name: no folder).</summary>
    public string? Name { get; init; }

    /// <summary>The file's size in bytes.</summary>
    public long Size { get; init; }

    /// <summary>When the file was last changed on the guest's computer, kept on the file.</summary>
    public DateTimeOffset? Modified { get; init; }
}
