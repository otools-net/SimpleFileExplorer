namespace Otools.Net.Sfe.Core.Files.ChunkedUploads;

/// <summary>An upload not finished yet: what the uploader's browser needs to go on (also after a reload).</summary>
/// <param name="Id">The upload, as its chunks name it.</param>
/// <param name="Target">The folder it goes into (root-relative).</param>
/// <param name="Name">The file's name, or its path below <paramref name="Target"/>.</param>
/// <param name="Size">The file's size in bytes.</param>
/// <param name="Received">Bytes stored so far: the next chunk starts there.</param>
/// <param name="Modified">The file's modification time on the uploader's computer.</param>
/// <param name="OwnerId">The uploader's account; null when nobody was signed in.</param>
/// <param name="OwnerName">The uploader's name.</param>
/// <param name="Started">When the upload started.</param>
/// <param name="LastActivity">When its last chunk came.</param>
/// <param name="ShareId">
/// The public link (a drop link) a guest sends it through; null for an account's upload. Such uploads are never
/// listed for an account (only for the space's administrators) and count towards the link's total while unfinished.
/// </param>
public sealed record UploadInfo(
    string Id,
    string Target,
    string Name,
    long Size,
    long Received,
    DateTimeOffset? Modified,
    int? OwnerId,
    string OwnerName,
    DateTimeOffset Started,
    DateTimeOffset LastActivity,
    long? ShareId = null
);
