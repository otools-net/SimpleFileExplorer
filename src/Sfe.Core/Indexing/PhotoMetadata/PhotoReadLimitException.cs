namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// A metadata read stopped by <see cref="BoundedReadStream"/>: the file is treated as one without details, not read
/// again until it changes.
/// </summary>
public sealed class PhotoReadLimitException(string message) : IOException(message);
