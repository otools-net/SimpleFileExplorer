using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Connections.Listings;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.ConnectionFiles;

/// <summary>A page of a connection's folder as the browse route asks it (<see cref="ConnectionBrowsing"/>).</summary>
/// <param name="Open">The connection, opened for the request.</param>
/// <param name="Here">What the session may do in the folder (it sees it, or only passes through it).</param>
/// <param name="Asked">The folder, page and order asked.</param>
/// <param name="Filter">The children folder rules leave out (<see cref="ConnectionFolders.ListingFilterOf"/>).</param>
/// <param name="ReadOnly">Why the session can change no file in the folder (<see cref="ConnectionAccessReport"/>);
/// null when it can.</param>
internal sealed record ConnectionBrowseRequest(
    OpenConnection Open,
    FolderAccess Here,
    RemoteListingQuery Asked,
    ListingFilter? Filter,
    ReadOnlyReason? ReadOnly = null
);
