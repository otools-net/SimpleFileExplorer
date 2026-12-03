namespace Otools.Net.Sfe.Core.Connections.Uploading;

/// <summary>
/// A <see cref="RemoteUpload"/> as <see cref="RemoteUploadRecords"/> writes it: the provider's session protected as
/// the connections' credentials are (<see cref="ICredentialProtector"/>), so the file alone gives nobody the session.
/// </summary>
public sealed class RemoteUploadRecord
{
    /// <summary>SFE's id of the upload (<see cref="RemoteUpload.Id"/>).</summary>
    public required string Id { get; init; }

    /// <summary>The connection it goes into.</summary>
    public required int ConnectionId { get; init; }

    /// <summary>The library the upload was started from.</summary>
    public required int TenantId { get; init; }

    /// <summary>The account uploading.</summary>
    public required int OwnerId { get; init; }

    /// <summary>That account's name, to show.</summary>
    public required string OwnerName { get; init; }

    /// <summary>The folder it goes into, relative to the connection's root.</summary>
    public required string Target { get; init; }

    /// <summary>The file's name, or its path below <see cref="Target"/> for a folder upload.</summary>
    public required string Name { get; init; }

    /// <summary>The file's size in bytes.</summary>
    public required long Size { get; init; }

    /// <summary>The file's date on the uploader's computer.</summary>
    public DateTimeOffset? Modified { get; init; }

    /// <summary>The provider's upload session, protected.</summary>
    public required string ProtectedSession { get; init; }

    /// <summary>When the upload began.</summary>
    public required DateTimeOffset Started { get; init; }

    /// <summary>Bytes the provider has.</summary>
    public long Received { get; init; }

    /// <summary>When a part last arrived.</summary>
    public DateTimeOffset LastActivity { get; init; }
}
