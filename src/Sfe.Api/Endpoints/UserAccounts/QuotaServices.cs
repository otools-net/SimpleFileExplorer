using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access.Quotas;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>What the storage limits' routes take from the container (bound with <c>[AsParameters]</c>).</summary>
internal sealed record QuotaServices(CurrentAccess Current, StorageQuotas Quotas);
