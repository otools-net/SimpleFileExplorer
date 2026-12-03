using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Settings;

namespace Otools.Net.Sfe.Api.Endpoints.AppSettings;

/// <summary>
/// What the routes saving settings take from the container (bound with <c>[AsParameters]</c>; none of it is in the
/// OpenAPI document): the kinds of connections are checked against the whole server's providers.
/// </summary>
internal sealed record SettingsServices(SettingsService Settings, CurrentAccess Current, ConnectionProviders Providers);
