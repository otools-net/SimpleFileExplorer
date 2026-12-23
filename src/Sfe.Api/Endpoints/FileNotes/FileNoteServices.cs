using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Notes;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.FileNotes;

/// <summary>
/// What every route of the file descriptions takes from the container (bound with <c>[AsParameters]</c>; none of it
/// is in the OpenAPI document).
/// </summary>
internal sealed record FileNoteServices(
    FileNoteService Service,
    FileNoteViews Views,
    CurrentAccess Current,
    LibraryPaths Paths
);
