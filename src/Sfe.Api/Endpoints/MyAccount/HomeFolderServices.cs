using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Access.Quotas;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>What choosing a home folder takes from the container (bound with <c>[AsParameters]</c>).</summary>
internal sealed record HomeFolderServices(
    HomeFolderService Service,
    StorageQuotas Quotas,
    CurrentAccess Current,
    LibraryPaths Paths
);
