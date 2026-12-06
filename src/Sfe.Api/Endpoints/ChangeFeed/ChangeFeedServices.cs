using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Connections.Indexing.Following;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Files.Writing;
using Otools.Net.Sfe.Core.KeepAlive;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Library.Watching;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Api.Endpoints.ChangeFeed;

/// <summary>
/// What the change feed takes from the container for the library's folders, keep alive, the trash and the runs of
/// background tasks that ended, and how many feeds a caller may keep open (bound with <c>[AsParameters]</c>; none
/// of it is in the OpenAPI document).
/// </summary>
internal sealed record ChangeFeedServices(
    LibraryBrowser Browser,
    FolderWatchers Watchers,
    ConnectionWatchers ConnectionWatchers,
    KeepAliveService KeepAlive,
    TrashChanges Trash,
    ItemsBeingWritten Writing,
    TaskEndings TaskEndings,
    DropArrivals Drops,
    LibraryPaths Paths,
    CurrentAccess Current,
    IHttpContextAccessor Accessor,
    ChangeFeedLimit Limit
);
