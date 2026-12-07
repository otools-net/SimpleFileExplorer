using Microsoft.AspNetCore.Mvc;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.ConnectionFiles;
using Otools.Net.Sfe.Api.Endpoints.ConnectionWrites;
using Otools.Net.Sfe.Api.Security.PlayerLinks;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.ItemChanges;
using Otools.Net.Sfe.Core.Connections.Listings;
using Otools.Net.Sfe.Core.Connections.Rules;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;

/// <summary>How a kind of connection is set up on this server (Administration › Connections).</summary>
/// <param name="Kind">The kind (<c>dropbox</c>, <c>google-drive</c>…).</param>
/// <param name="Name">Its name, shown.</param>
/// <param name="Offered">Allowed by the settings and configured enough to sign in (Dropbox: an app key; Google
/// Drive: a client ID and secret).</param>
/// <param name="ReturnAddress">What to register at the provider for the redirect sign-in, as this request reached
/// the server.</param>
/// <param name="AppSecret">For a provider with a registered app: <c>none</c>, <c>page</c> (typed on the page) or
/// <c>configuration</c> (which wins); null for other kinds.</param>
/// <param name="Icon">The name of its icon in the web client.</param>
/// <param name="Allowed">The settings allow the kind (connections on, the kind among those allowed), set up or
/// not.</param>
/// <param name="Fields">The settings of its app, typed by whoever runs the server (saved as server settings, by
/// <c>key</c>); empty for a kind without an app.</param>
/// <param name="AppSecretRequired">Signing in needs the app's secret (Google Drive): the kind is not offered
/// without it.</param>
public sealed record ProviderSetupView(
    string Kind,
    string Name,
    bool Offered,
    string ReturnAddress,
    string? AppSecret,
    string Icon,
    bool Allowed,
    IReadOnlyList<ProviderSetupField> Fields,
    bool AppSecretRequired
)
{
    /// <summary>No secret set.</summary>
    public const string NoSecret = "none";

    /// <summary>The secret was typed on the page.</summary>
    public const string SecretOnPage = "page";

    /// <summary>The secret is in the server's configuration.</summary>
    public const string SecretInConfiguration = "configuration";
}

/// <summary>A setting of a provider's app, with its value in effect at the server's level.</summary>
/// <param name="Key">The setting's key (<c>connections.dropbox.appKey</c>), for <c>PATCH api/settings</c>.</param>
/// <param name="Id">The field's id in its provider's app (<c>appKey</c>).</param>
/// <param name="Label">Its label.</param>
/// <param name="Hint">What to type, in a sentence.</param>
/// <param name="Pattern">What a value must match, whole (a regular expression).</param>
/// <param name="Value">The value in effect at the server's level; null when none.</param>
public sealed record ProviderSetupField(
    string Key,
    string Id,
    string Label,
    string Hint,
    string Pattern,
    string? Value
);

/// <summary>A provider app's secret, as typed.</summary>
public sealed record AppSecretInput(string? Secret);

/// <summary>What the person brings back to end a sign-in (the code the provider showed).</summary>
public sealed record SignInCompletionInput(string? State, Dictionary<string, string>? Fields);

/// <summary>What the provider's redirect brings back (bound with <c>[AsParameters]</c>).</summary>
/// <param name="Code">The code to exchange for the connection's tokens.</param>
/// <param name="State">The sign-in it ends, as SFE began it.</param>
/// <param name="Error">Set when the person refused at the provider, or it failed.</param>
/// <param name="Request">The request, for the server's address.</param>
internal sealed record OAuthCallback(string? Code, string? State, string? Error, HttpRequest Request);

/// <summary>The connections of a session (<c>GET api/connections</c>).</summary>
/// <param name="Usable">Those it may use in its library, and how far.</param>
/// <param name="Managed">Those it manages, by name.</param>
/// <param name="Groups">The groups of its library, to give connections to (<c>connections.library</c>; else
/// empty).</param>
/// <param name="Libraries">Every library, to offer server connections to (<c>connections.server</c>; else
/// empty).</param>
public sealed record ConnectionsView(
    IReadOnlyList<UsableConnection> Usable,
    IReadOnlyList<ManagedConnection> Managed,
    IReadOnlyList<NamedItem> Groups,
    IReadOnlyList<NamedItem> Libraries
);

/// <summary>Something to pick by name (a group, a library).</summary>
public sealed record NamedItem(int Id, string Name);

/// <summary>A connection the session manages, and what it may do with it.</summary>
/// <param name="Connection">The connection.</param>
/// <param name="Manage">Rename, switch, sign in again (an account's own, or its level's right).</param>
/// <param name="Remove">Remove (also the server's administrators for an account's connection).</param>
public sealed record ManagedConnection(
    Otools.Net.Sfe.Core.Connections.ConnectionInfo Connection,
    bool Manage,
    bool Remove
);

/// <summary>The libraries a server-level connection is offered to.</summary>
/// <param name="AllLibraries">Every library, those made later too.</param>
/// <param name="LibraryIds">The libraries, when not every one.</param>
public sealed record ConnectionLibrariesInput(bool AllLibraries, int[]? LibraryIds);

/// <summary>The groups of the request's library using a connection, with their level (Read or Write).</summary>
public sealed record ConnectionGroupsInput(
    Dictionary<int, Otools.Net.Sfe.Core.Access.FolderPolicies.FolderLevel>? Groups
);

/// <summary>A page of a connection's folder (<c>GET api/connections/{id}/browse</c>).</summary>
public sealed record ConnectionBrowseQuery(
    [FromQuery(Name = "path")] string? Path = null,
    [FromQuery(Name = "offset")] int Offset = 0,
    [FromQuery(Name = "limit")] int? Limit = null,
    [FromQuery(Name = "sort")] string? Sort = null,
    [FromQuery(Name = "desc")] bool Desc = false,
    [FromQuery(Name = "nameFilter")] string? NameFilter = null
);

/// <summary>A page of a connection's folder: the library's listing, and what the connection can do.</summary>
/// <param name="ConnectionId">The connection.</param>
/// <param name="Name">Its name.</param>
/// <param name="Kind">Its provider's kind (<c>dropbox</c>).</param>
/// <param name="Listing">As <c>GET api/browse</c> gives it; paths are relative to the connection's root folder,
/// whose breadcrumb is the connection's name. While <paramref name="HasMore"/>, <c>total</c> counts what was read so
/// far.</param>
/// <param name="Access"><c>read</c> or <c>write</c>: how far the session uses the connection.</param>
/// <param name="Sorted">The sort asked for was applied; false for a folder too large to read whole (the provider's
/// order).</param>
/// <param name="HasMore">The folder has more items than <c>total</c>: the next pages read them.</param>
/// <param name="Capabilities">What its provider can do.</param>
public sealed record ConnectionListing(
    int ConnectionId,
    string Name,
    string Kind,
    DirectoryListing Listing,
    FolderLevel Access,
    bool Sorted,
    bool HasMore,
    ProviderCapabilities Capabilities
);

/// <summary>The properties of one item of a connection (<c>GET api/connections/{id}/files/properties</c>).</summary>
/// <param name="Item">As a listing shows it; the root folder is named after the connection.</param>
/// <param name="Kind">The provider's kind (<c>dropbox</c>).</param>
/// <param name="Account">The provider's account, only on the caller's own (account-level) connection.</param>
/// <param name="ContentHash">The file's content hash as the provider gives it; null for a folder or none.</param>
/// <param name="HashName">The kind of hash (<see cref="ProviderCapabilities.ContentHash"/>).</param>
/// <param name="Downloadable">False for what has no content to read (an online document of the provider).</param>
/// <param name="Access">What the caller may do with it and why not (agents/docs/features/item-access.md); `disk`
/// is the storage's side.</param>
public sealed record ConnectionItemProperties(
    LibraryItem Item,
    string Kind,
    string? Account,
    string? ContentHash,
    string? HashName,
    bool Downloadable,
    ItemAccess? Access = null
);

/// <summary>What the listing of a connection's folder uses (bound with <c>[AsParameters]</c>): the provider's
/// reads (<paramref name="Listings"/>) or the library's index of it (<paramref name="IndexListings"/>).</summary>
internal sealed record ConnectionBrowseServices(
    RemoteListings Listings,
    MediaClassifier Classifier,
    Microsoft.Extensions.Options.IOptionsMonitor<Otools.Net.Sfe.Core.Options.SfeOptions> Options,
    Otools.Net.Sfe.Core.Connections.Indexing.ConnectionIndexes Indexes,
    Otools.Net.Sfe.Core.Connections.Indexing.IndexListings.RemoteIndexListings IndexListings,
    Otools.Net.Sfe.Core.Connections.Indexing.IndexTags.RemoteFileTags Tags,
    Otools.Net.Sfe.Core.Connections.Indexing.RemoteMediaRows Media
);

/// <summary>What the zips of a connection's files use (bound with <c>[AsParameters]</c>).</summary>
internal sealed record ConnectionArchiveServices(
    ArchiveLinks Links,
    Otools.Net.Sfe.Core.Files.ZipArchives.Archives Archives,
    ILogger<Otools.Net.Sfe.Core.Files.ZipArchives.Archives> Logger
);

/// <summary>What the routes changing a connection's files use besides the connection (bound with
/// <c>[AsParameters]</c>); <paramref name="Rules"/>, <paramref name="Accounts"/> and <paramref name="Loggers"/> for
/// the folder rules following a move (<see cref="ConnectionMoves"/>); <paramref name="Changes"/> tells the indexes and
/// the open listings what changed.</summary>
internal sealed record ConnectionWriteServices(
    RemoteListings Listings,
    MediaClassifier Classifier,
    ConnectionRuleService Rules,
    Otools.Net.Sfe.Core.Access.AccessService Accounts,
    ILoggerFactory Loggers,
    ConnectionChanges Changes
);

/// <summary>Files and folders of a connection moved or copied into one of its folders.</summary>
/// <param name="Kind"><c>move</c> or <c>copy</c>.</param>
/// <param name="Paths">The items, relative to the connection's root folder.</param>
/// <param name="Target">The folder they go into.</param>
/// <param name="Conflict"><c>fail</c> (default), <c>keepBoth</c> (the provider's numbering) or <c>replace</c> (a
/// file only, never a folder).</param>
/// <param name="KeepAccess">For a move that would let more of the library's people see or change a folder (409
/// <c>access-gains</c> when not given): true pins the access they have now, false moves it as asked.</param>
public sealed record ConnectionTransferRequest(
    string? Kind,
    IReadOnlyList<string>? Paths,
    string? Target,
    string? Conflict = null,
    bool? KeepAccess = null
);

/// <summary>What became of each item of a <see cref="ConnectionTransferRequest"/>, in its order.</summary>
public sealed record ConnectionTransferResults(IReadOnlyList<ConnectionTransferItem> Items);

/// <summary>What became of one item of a transfer.</summary>
/// <param name="Path">The item, as asked.</param>
/// <param name="Status">Done, or why not.</param>
/// <param name="Message">Why it was not done, for the person.</param>
/// <param name="Item">The item where it is now, when <paramref name="Status"/> is Done.</param>
public sealed record ConnectionTransferItem(
    string Path,
    Otools.Net.Sfe.Core.Files.FileChanges.FileOperationStatus Status,
    string? Message = null,
    LibraryItem? Item = null
);

/// <summary>One move or copy of a <see cref="ConnectionTransferRequest"/>, as checked.</summary>
internal sealed record ConnectionTransferStep(
    OpenConnection Open,
    string Target,
    RemoteConflict Conflict,
    bool Move,
    MediaClassifier Classifier,
    ConnectionMoves Moves
);

/// <summary>What the uploads into a connection use besides the connection (bound with <c>[AsParameters]</c>).</summary>
internal sealed record ConnectionUploadServices(
    RemoteUploads Uploads,
    RemoteListings Listings,
    MediaClassifier Classifier,
    Microsoft.Extensions.Options.IOptionsMonitor<Otools.Net.Sfe.Core.Options.SfeOptions> Options,
    ConnectionChanges Changes
);

/// <summary>An upload into a connection being changed by a request, its gate held.</summary>
internal sealed record ConnectionUploadStep(
    ConnectionFileServices Files,
    OpenConnection Open,
    ConnectionUploadServices Services,
    RemoteUpload Upload
);
