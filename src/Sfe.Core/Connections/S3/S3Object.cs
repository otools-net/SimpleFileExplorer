namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>An object of a bucket as a listing or a <c>HEAD</c> tells it.</summary>
/// <param name="Key">Its whole key (a folder's marker ends in <c>/</c>).</param>
/// <param name="Size">Its bytes.</param>
/// <param name="Modified">When it was written (UTC); null when not told.</param>
internal sealed record S3Object(string Key, long Size, DateTime? Modified);
