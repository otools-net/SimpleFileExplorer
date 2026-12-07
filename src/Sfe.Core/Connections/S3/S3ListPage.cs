namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>A page of <c>ListObjectsV2</c>.</summary>
/// <param name="Objects">The objects of the page (with a delimiter: those directly under the prefix).</param>
/// <param name="Prefixes">With a delimiter, the folders directly under the prefix, each ending in it.</param>
/// <param name="Next">The continuation token of the next page; null on the last one.</param>
internal sealed record S3ListPage(IReadOnlyList<S3Object> Objects, IReadOnlyList<string> Prefixes, string? Next);
