using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Api.Endpoints.FileTagging;

/// <summary>
/// What the route tagging files takes from the container (bound with <c>[AsParameters]</c>; none of it is in the
/// OpenAPI document): the tags given are kept in the activity.
/// </summary>
internal sealed record TagChangeServices(
    TagService Service,
    LibraryPaths Paths,
    CurrentAccess Current,
    ActivityRecorder Activity
);
