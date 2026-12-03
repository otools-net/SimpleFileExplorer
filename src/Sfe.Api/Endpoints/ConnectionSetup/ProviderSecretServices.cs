using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.SignIns;

namespace Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;

/// <summary>What setting or removing a provider app's secret uses (bound with <c>[AsParameters]</c>).</summary>
internal sealed record ProviderSecretServices(
    ConnectionProviders Providers,
    ProviderSecrets Secrets,
    CurrentAccess Current,
    ILoggerFactory Loggers
);
