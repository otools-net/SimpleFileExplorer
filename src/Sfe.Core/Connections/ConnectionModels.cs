using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.SignIns;

namespace Otools.Net.Sfe.Core.Connections;

/// <summary>
/// A connection as those who manage it see it: never its credentials (<see cref="Data.Connection.Credentials"/>).
/// </summary>
/// <param name="Id">The connection's id.</param>
/// <param name="Kind">The provider's kind (<see cref="IConnectionProvider.Kind"/>).</param>
/// <param name="Name">Its name, shown beside the libraries.</param>
/// <param name="Level">Whose it is: an account's, a library's or the server's.</param>
/// <param name="OwnerId">Account level: the account it is private to.</param>
/// <param name="TenantId">Library level: the library it belongs to.</param>
/// <param name="AllTenants">Server level: offered to every library, those made later too.</param>
/// <param name="TenantIds">Server level: the libraries it is offered to besides <paramref name="AllTenants"/>.</param>
/// <param name="RootPath">The folder of the remote storage it shows as its root; empty for all of it.</param>
/// <param name="Account">Whose storage it is at the provider, to show (an e-mail address).</param>
/// <param name="State">Whether the storage can be opened, or needs signing in again.</param>
/// <param name="Disabled">Kept, with its groups and rules, but nobody uses it.</param>
/// <param name="ReadOnly">Nothing is changed in the storage through SFE, whatever the groups allow.</param>
/// <param name="Created">When it was made.</param>
/// <param name="CreatedById">The account that made it; null when it is gone.</param>
/// <param name="Groups">Who uses it, by group: all of them, or those of one library when listed for it.</param>
public sealed record ConnectionInfo(
    int Id,
    string Kind,
    string Name,
    ConnectionLevel Level,
    int? OwnerId,
    int? TenantId,
    bool AllTenants,
    IReadOnlyList<int> TenantIds,
    string RootPath,
    string? Account,
    ConnectionState State,
    bool Disabled,
    bool ReadOnly,
    DateTime Created,
    int? CreatedById,
    IReadOnlyList<ConnectionGroupInfo> Groups
);

/// <summary>A group of library <paramref name="TenantId"/> using a connection at <paramref name="Level"/>.</summary>
public sealed record ConnectionGroupInfo(int GroupId, int TenantId, FolderLevel Level);

/// <summary>A connection to make, before its sign-in's grant is added.</summary>
/// <param name="Kind">The provider's kind (<see cref="IConnectionProvider.Kind"/>).</param>
/// <param name="Name">Its name; a blank one is refused.</param>
/// <param name="Level">Whose it will be: an account's, a library's or the server's.</param>
/// <param name="OwnerId">Account level: whose it is.</param>
/// <param name="TenantId">Library level: whose it is.</param>
/// <param name="RootPath">The folder of the remote storage it shows (<see cref="RemotePaths"/>); empty or null for
/// all of it.</param>
/// <param name="Uses">The groups that use it as soon as it is made (<see cref="ConnectionFirstUses"/>).</param>
public sealed record ConnectionDraft(
    string Kind,
    string? Name,
    ConnectionLevel Level,
    int? OwnerId = null,
    int? TenantId = null,
    string? RootPath = null,
    ConnectionUses? Uses = null
);

/// <summary>Groups of library <paramref name="TenantId"/> that use a connection, Read or Write.</summary>
public sealed record ConnectionUses(int TenantId, IReadOnlyDictionary<int, FolderLevel> Groups);

/// <summary>What a manager changes in a connection; null keeps the value.</summary>
public sealed record ConnectionChange(
    string? Name = null,
    bool? Disabled = null,
    bool? ReadOnly = null,
    string? RootPath = null
);

/// <summary>A connection signed in again.</summary>
/// <param name="Connection">The connection as it is now.</param>
/// <param name="OtherAccount">The provider's account is not the one it was signed in to before: whoever uses the
/// connection now sees other files.</param>
public sealed record ConnectionReauthorized(ConnectionInfo Connection, bool OtherAccount);

/// <summary>Who asks to use connections, in which library (<see cref="ConnectionAccess"/>).</summary>
/// <param name="TenantId">The library of the request.</param>
/// <param name="UserId">Null for a visitor without an account: never any connection.</param>
/// <param name="IsServerAdmin">A server administrator: Write in every library- or server-level connection it
/// reaches.</param>
/// <param name="IsGuest">A guest account or a visitor: never any connection.</param>
public sealed record ConnectionSubject(int TenantId, int? UserId, bool IsServerAdmin, bool IsGuest);

/// <summary>A connection a subject may use, and how far (<see cref="FolderLevel.Read"/> or Write).</summary>
public sealed record UsableConnection(
    int Id,
    string Kind,
    string Name,
    ConnectionLevel Level,
    ConnectionState State,
    FolderLevel Access,
    bool ReadOnly = false
);

/// <summary>What a person asks to connect (<see cref="ConnectionSignInFlow.BeginAsync"/>).</summary>
/// <param name="Kind">The provider's kind (<see cref="IConnectionProvider.Kind"/>).</param>
/// <param name="Level">Whose it will be: an account's, a library's or the server's.</param>
/// <param name="Name">Its name; a blank one is refused.</param>
/// <param name="Method">One of the kind's <see cref="IConnectionProvider.SignInMethods"/>.</param>
/// <param name="RootPath">The folder of the remote storage it shows; empty or null for all of it.</param>
/// <param name="Fields">The method's fields as filled, by id.</param>
/// <param name="Groups">The groups of the request's library that use it once made (library and server levels), Read
/// or Write, by group id.</param>
/// <param name="Return">Where the provider's redirect lands in the web client.</param>
/// <param name="App">The settings of the kind's app by field id (<see cref="ProviderApp"/>), for a kind not set up
/// yet: checked as if saved, and saved as server settings when the sign-in begins (needs
/// <c>server.settings</c>).</param>
public sealed record ConnectRequest(
    string Kind,
    ConnectionLevel Level,
    string? Name,
    SignInKind Method,
    string? RootPath = null,
    IReadOnlyDictionary<string, string>? Fields = null,
    IReadOnlyDictionary<int, FolderLevel>? Groups = null,
    SignInReturn Return = SignInReturn.Connections,
    IReadOnlyDictionary<string, string>? App = null
);

/// <summary>Who signs in, and where it goes back to (<see cref="ConnectionSignInFlow"/>).</summary>
/// <param name="UserId">The account signing in.</param>
/// <param name="TenantId">The library of the request: a library-level connection is that library's.</param>
/// <param name="ReturnAddress">Where the provider sends the browser back (redirect flow).</param>
public sealed record SignInContext(int UserId, int TenantId, string ReturnAddress);

/// <summary>A sign-in waiting for the person (<see cref="PendingSignIns"/>).</summary>
/// <param name="State">The random value the sign-in is found by when the person comes back.</param>
/// <param name="UserId">The account that began it: no other may end it.</param>
/// <param name="Draft">The connection to make.</param>
/// <param name="Method">How the person signs in.</param>
/// <param name="Pending">The provider's <see cref="SignInStep.Pending"/>: server side only.</param>
/// <param name="ReturnAddress">Where the provider sends the browser back (redirect flow).</param>
/// <param name="ConnectionId">Set when an existing connection is signed in to again.</param>
/// <param name="Expires">When it is forgotten.</param>
/// <param name="Return">Where the provider's redirect lands in the web client.</param>
public sealed record PendingSignIn(
    string State,
    int UserId,
    ConnectionDraft Draft,
    SignInKind Method,
    string? Pending,
    string? ReturnAddress,
    int? ConnectionId = null,
    DateTimeOffset Expires = default,
    SignInReturn Return = SignInReturn.Connections
);

/// <summary>A sign-in ended: the connection made, or signed in to again.</summary>
/// <param name="Connection">The connection as it is now.</param>
/// <param name="Reconnected">An existing connection was signed in to again (same id, groups and rules).</param>
/// <param name="OtherAccount">Signed in again to another account of the provider than before.</param>
public sealed record SignInDone(ConnectionInfo Connection, bool Reconnected = false, bool OtherAccount = false);

/// <summary>A sign-in begun: done (<paramref name="Connection"/>), or what the person does next.</summary>
/// <param name="Connection">The connection, when the sign-in is already done; null while the person has more to
/// do.</param>
/// <param name="Address">Where the browser goes (the provider's page).</param>
/// <param name="State">Brought back with the code (code flow: sent with it to complete).</param>
/// <param name="Fields">What the person brings back (the code).</param>
public sealed record SignInBegun(
    ConnectionInfo? Connection,
    string? Address = null,
    string? State = null,
    IReadOnlyList<SignInField>? Fields = null
);

/// <summary>Signing an existing connection in again (<see cref="ConnectionSignInFlow.BeginReconnectAsync"/>).</summary>
public sealed record SignInAgain(SignInKind Method, IReadOnlyDictionary<string, string>? Fields = null);
