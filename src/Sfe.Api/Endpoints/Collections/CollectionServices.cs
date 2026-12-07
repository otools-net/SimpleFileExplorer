using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Collections;

/// <summary>
/// What the routes of collections take from the container (bound with <c>[AsParameters]</c>; none of it is in the
/// OpenAPI document).
/// </summary>
internal sealed record CollectionServices(
    CollectionStore Store,
    CollectionItemWriter Writer,
    CollectionReader Reader,
    CurrentAccess Current,
    LibraryPaths Paths,
    AccessService Accounts
);
