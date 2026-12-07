using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.TextFiles;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>
/// What the playlist route takes from the container (bound with <c>[AsParameters]</c>; none of it is in the OpenAPI
/// document).
/// </summary>
internal sealed record PlaylistServices(
    FileContent Content,
    LibraryPaths Paths,
    ServerFiles ServerFiles,
    WorkFolder Work,
    CurrentAccess Current,
    LibraryBrowser Browser,
    TagService Tags,
    ILogger<PlaylistView> Logger
);
