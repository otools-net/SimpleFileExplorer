namespace Otools.Net.Sfe.Core.Connections.Uploading;

/// <summary>Whose uploads are asked for: a person, in a library, into one connection.</summary>
public sealed record RemoteUploadOwner(int ConnectionId, int TenantId, int UserId);

/// <summary>A new upload into a connection, checked by the route.</summary>
public sealed class RemoteUploadStart
{
    /// <summary>The connection it goes into.</summary>
    public required int ConnectionId { get; init; }

    /// <summary>The library it is started from.</summary>
    public required int TenantId { get; init; }

    /// <summary>The account uploading.</summary>
    public required int OwnerId { get; init; }

    /// <summary>That account's name, to show.</summary>
    public required string OwnerName { get; init; }

    /// <summary>The folder, relative to the connection's root (normalised).</summary>
    public required string Target { get; init; }

    /// <summary>The name, or a path below <see cref="Target"/> (each part a valid name).</summary>
    public required string Name { get; init; }

    /// <summary>The file's size in bytes.</summary>
    public required long Size { get; init; }

    /// <summary>The file's date on the uploader's computer; null when not told.</summary>
    public DateTimeOffset? Modified { get; init; }
}
