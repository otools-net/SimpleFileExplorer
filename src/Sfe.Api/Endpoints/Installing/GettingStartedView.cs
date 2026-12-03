using Otools.Net.Sfe.Core.Access.ServerSetup;

namespace Otools.Net.Sfe.Api.Endpoints.Installing;

/// <summary>The getting-started checklist's items the session may see, in order.</summary>
public sealed record GettingStartedView(IReadOnlyList<GettingStartedItem> Items);
