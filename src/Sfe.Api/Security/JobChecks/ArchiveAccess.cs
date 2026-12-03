using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Security.JobChecks;

/// <summary>
/// What a person may put in a zip (a download, or a compression into the library): what they see and may download, by
/// their access at the time it is made; never the server's files nor a work folder.
/// </summary>
public sealed class ArchiveAccess(AccessState state, LibraryPaths paths, ServerFiles serverFiles, WorkFolder work)
    : IArchiveAccess
{
    /// <inheritdoc/>
    public ArchiveVerdict Check(string path) =>
        state.Check(paths, path, Rights.ViewFiles) switch
        {
            PathVerdict.NotFound => ArchiveVerdict.Hidden,
            PathVerdict.Allowed when state.Check(paths, path, Rights.Download) == PathVerdict.Allowed =>
                ArchiveVerdict.Allowed,
            _ => ArchiveVerdict.Refused,
        };

    /// <inheritdoc/>
    public bool IsProtected(string fullPath) => FileEndpoints.Protected(fullPath, serverFiles, work);

    /// <inheritdoc/>
    public bool IsProtectedReal(string realPath) => serverFiles.ContainsReal(realPath) || work.Contains(realPath);
}
