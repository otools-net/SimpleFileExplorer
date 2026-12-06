namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>A guest's file being sent through a drop link: how much the server has.</summary>
/// <param name="Id">The upload, as its chunks name it.</param>
/// <param name="Size">The file's size in bytes.</param>
/// <param name="Received">Bytes the server has: the next chunk starts there.</param>
public sealed record SharedUpload(string Id, long Size, long Received);
