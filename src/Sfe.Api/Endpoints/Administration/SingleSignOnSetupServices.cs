using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access.SingleSignOn;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>
/// What the routes of <see cref="SingleSignOnSetupEndpoints"/> use (bound with <c>[AsParameters]</c>).
/// </summary>
internal sealed record SingleSignOnSetupServices(
    SettingLayers Layers,
    IConfiguration Configuration,
    ClientSecret Secret,
    OidcClient Client,
    CurrentAccess Current,
    ILoggerFactory Loggers
);
