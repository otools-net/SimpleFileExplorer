using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <param name="Path">The folder, relative to the library root (empty for the root).</param>
/// <param name="Order">The order the account keeps for it; null when it keeps none (the folder is listed in the
/// order of the others).</param>
public sealed record FolderOrderView(string Path, ListingOrder? Order);

/// <param name="Path">A folder of the library, relative to its root (empty for the root).</param>
/// <param name="Sort">The field: name, modified, size or type (a search's own orders are not folder orders).</param>
/// <param name="Descending">Largest, latest or last first.</param>
public sealed record FolderOrderInput(string? Path, string? Sort, bool Descending = false);
