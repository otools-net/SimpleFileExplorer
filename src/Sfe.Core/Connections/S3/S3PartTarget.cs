namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>A multipart upload under way: the key it makes and the service's id of it.</summary>
internal sealed record S3PartTarget(string Key, string UploadId);
