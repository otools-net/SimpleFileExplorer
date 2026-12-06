namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// A chunk a guest sends: the upload, the offset it starts at, its bytes and their SHA-256 when given.
/// </summary>
internal sealed record DropChunk(string UploadId, long Offset, Stream Body, byte[]? Sha256);
