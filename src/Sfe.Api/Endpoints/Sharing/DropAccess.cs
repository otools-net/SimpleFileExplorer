using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What a guest of a drop link may do with an upload: what the link's owner may do now, in the link's folder only
/// (a file lands there and nowhere else, no folder is made on the way). Asked at the start and again at the finish.
/// </summary>
internal sealed class DropAccess(SharedScope scope) : IUploadAccess
{
    public Task<bool> MayAsync(string path, string right) =>
        Task.FromResult(
            scope.Share.Path is { } folder
                && LibraryPaths.PathComparer.Equals(path, folder)
                && scope.Owner.Check(scope.Paths, path, right) == PathVerdict.Allowed
        );

    public bool IsProtected(string fullPath) =>
        FileEndpoints.ProtectedFromWrites(fullPath, scope.ServerFiles, scope.Work);
}
