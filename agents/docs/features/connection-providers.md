# Connection providers: adding a kind of storage

Code: `src/Sfe.Core/Connections/` `IConnectionProvider`, `IRemoteStorage`, `ProviderCapabilities`, `RemoteItem`,
`RemoteContent`, `RemoteStorageException`, `RemoteErrorKind`, `RemotePaths`, `OutboundPolicy`, `PublicAddresses`, `OutboundRule` (`TypedHosts`: `Sfe:Connections:AllowedHosts`; SFTP and FTP call
`OutboundPolicy.CheckTypedHost` before resolving), `ProviderSignInLimit` (10 refused sign-ins an hour per account, a
filter on the three sign-in routes),
`OutboundGuard`, `ConnectionProviders`, `ProviderApp`, `ProviderApps`, `SignInModels`; registration in
`Sfe.Core/ServiceCollectionExtensions.cs` (`AddSfeAccess`). Tests: `FakeStorageTests` (the contract),
`OutboundPolicyTests`, `RemotePathsTests`; `tests/Sfe.Tests/Infrastructure/Connections/FakeProvider.cs` (with
`FakeAccount`, `FakeStorage`). Built: [dropbox](dropbox.md), [google-drive](google-drive.md), [webdav](webdav.md),
[nextcloud](nextcloud.md) (a kind on WebDAV's code), [sftp](sftp.md) and [ftp](ftp.md) (both on the shared `FileServers/`
code), [s3-connections](s3-connections.md) (S3-compatible, its own SigV4 signing). The
model and rules: [connections](connections.md).

**Done when a kind is added by writing one folder of code** (`Connections/<Kind>/`) and registering it: no route,
client component or table changes.

## Steps

1. `Connections/<Kind>/<Kind>Provider.cs` implementing `IConnectionProvider`, registered with
   `services.AddSingleton<IConnectionProvider, …>()` in `AddSfeAccess`; `ConnectionProviders` (`Find(kind)`,
   `Offered(options)`, `IsAllowed(kind, options)`) picks it up. A kind reached through an app whoever runs the
   server registers at the provider declares it: [Provider apps](#provider-apps-settings-and-secret) below.
2. `<Kind>Storage` implementing `IRemoteStorage`; an error mapper turning every failure into one
   `RemoteStorageException` with a `RemoteErrorKind`.
3. Its tests: copy what `FakeStorageTests` asserts, against recorded answers given as the transport of
   `OutboundPolicy` (as `RecordedDropbox`, or a small fake of the service in memory as `FakeGoogleDrive`); never the
   real service.
4. A manual check list with a real account under `agents/tools/<kind>-check/` (as [dropbox](dropbox.md)'s).
5. User docs: its setup in `docs/administration/connections.md`.

## `IConnectionProvider`

- `Kind` (stored with each connection, named in `Sfe:Connections:Providers`), `Name`, `Icon` (a client icon name),
  `Capabilities`.
- `SignInMethods(options)`: the ways that work with the server's settings, preferred first; **empty = not configured,
  so not offered**. Kinds: `OAuthRedirect`, `OAuthCode`, `Password`, `Key`, each with its fields described as data
  (label, type text / secret / address): the client's form needs no code per provider.
- Sign-in in two calls: `BeginSignInAsync` answers the grant at once (a password kind) or an address plus a `Pending`
  secret **the server keeps** (`PendingSignIns`; a PKCE verifier); `CompleteSignInAsync` takes it back with what the
  person brought (code, fields). A later second step (SFTP's host key to accept) fits the step's `next`.
- `Open(credentials, rootPath, options)` gives an `IRemoteStorage` seen from `rootPath`. Providers get
  `ConnectionOptions` as an argument, never from DI.
- `TestAsync(options)`: the administrator's **Test** button; never throws for an answer of the provider.

## Provider apps (settings and secret)

- A provider with an app declares a static `ProviderApp` (kind, `ProviderAppField`s: id, label, hint, pattern, error;
  the id of its secret or null, `SecretRequired` when signing in needs it: Google Drive), answers it as
  `IConnectionProvider.App` (default null) and adds it to
  `ProviderApps.All` (one line; settings are static, so not found in DI). `EveryProviderAppIsListed` checks both.
- Nothing else is written per provider: a field is the server setting `connections.<kind>.<id>` (every
  `connections.*` key is server-level, `SettingCatalog.IsServerKey`; right `server.settings`), read from
  `Sfe:Connections:<Kind>:<Id>` in the configuration; validated by its pattern (`ConnectionSettings.Errors`).
- Values live in `ConnectionOptions.AppValue(kind, id)` / `SetAppValue` (methods, not properties: the binder would
  read a section of its own). **The configuration binder doesn't fill them**: every place binding `SfeOptions` calls
  `ProviderApps.Read(configuration, options)` after (`SettingLayers.Configured`, `AddLibraryOptions`'
  post-configure, `AddSfeCore`'s `configured`); a new one must too.
- In the settings, `ConnectionSettings.Apps` is `[JsonExtensionData]` (`Dictionary<string, JsonElement>`: a
  `JsonObject` there is written as invalid JSON), one object per kind beside the other properties, so the keys of
  1.x (`connections.dropbox.appKey`) and their `settings.json` shape are kept: no migration. Every declared field is
  there (null when unset); `Normalize` drops kinds and fields not declared.
- The OpenAPI generator can't describe extension data: `ProviderAppSchemas` (a document transformer) adds a schema
  per app (`DropboxSettings`, `GoogleDriveSettings` for `google-drive`) and the `ConnectionSettings` property naming
  it, so the v1 baseline keeps them (a new provider's app adds a schema: write the baseline again).
- The secret is never a setting: typed on the setup page (`PUT`/`DELETE …/providers/{kind}/secret`, 404 for a kind
  without one) into `ProviderSecrets`, or in the configuration (`Sfe:Connections:<Kind>:<Secret>`), which wins
  (`ProviderSecrets.Of`, `InConfiguration`).
- `GET api/connections/providers` lists every kind the server knows, set up or not (name order), and
  `…/{kind}` one: `offered` (allowed and `SignInMethods` not empty), `allowed`, `icon`, the return address,
  `appSecret` (`none` / `page` / `configuration`, null without one), `appSecretRequired` and `fields` (setting key, id, label, hint,
  pattern, value at the server's level). Saving a field is `PATCH api/settings?level=server` with its key.
- `POST connections/authorize` takes `app` (field id → value, `server.settings` only: 403 else) for a kind not set up
  (the add-a-connection wizard): `ProviderApps.Errors` (`app.<id>`), then `ConnectionSignInFlow.CheckAsync` with the
  options `WithApp` (a copy: the server level's are shared), then a real begin saves them through
  `SettingsService.SaveChangesAsync` (server level: locks apply) before signing in; `validateOnly` saves nothing.

## `IRemoteStorage`

- **Path-addressed**, relative to the connection's root folder: SFE's routes, rules and transfers speak paths. A
  provider of ids (Google Drive) resolves paths itself (a bounded cache per account: [google-drive](google-drive.md))
  and shows duplicate names apart; `RemoteItem.Id` carries the provider's id (opaque) for folder rules
  ([connection-folder-rules](connection-folder-rules.md)) and the index plan. `IAsyncDisposable`: the routes dispose
  it with the response.
- `ListAsync(path, cursor)` in pages (unordered is fine: [connection-files](connection-files.md) sorts a snapshot),
  `GetAsync` (null = missing), `OpenReadAsync(path, range)` answers `RemoteContent` (stream, the range actually
  served, total length: a provider without ranges serves the whole file), upload session `BeginUploadAsync(path,
  length)` (the file's intended place and size: Google Drive starts its session in that folder) /
  `AppendUploadAsync(upload, offset, part)` / `FinishUploadAsync(upload, target)` with a conflict mode,
  `CreateFolderAsync`, `MoveAsync` / `CopyAsync` (`RemoteConflict`), `DeleteAsync`, `ThumbnailAsync`,
  `ChangesAsync(cursor)`, `SpaceAsync` (null = doesn't tell).
- `RemoteChange` is a path and the item now (null = gone). A provider telling changes by id (Google Drive) may say
  less, and the index fills in the rest ([connection-index](connection-index.md#sync-connectionindexer)):
  `RemoteChange.GoneById(id)` (path empty) for what is gone or left the root folder, a folder's change alone (the
  index moves its rows when its id is elsewhere), `Unlisted` on a folder whose items the changes don't bring.
- A provider taking a file in one request (WebDAV's `PUT`) keeps the parts in a file of the server until `Finish`
  with `SpooledUploads` (its id is the session; free space checked at the start; idle files removed) and says
  `UploadsInParts` true: [webdav](webdav.md#uploads-spooleduploads). `UploadsInParts` false = no uploads there.
- A provider of paths over another protocol than http (SFTP; FTP) implements `FileServers/IFileServerSession` (its
  calls only) and gets `FileServerStorage` (name placing, recursive deletes, ranges, uploads into a partial file
  written at offsets) over pooled, recovering sessions (`FileServerSessionPool`, `RecoveringSession`):
  [sftp](sftp.md#sessions-pool-and-recovery). Its tests: the storage's over `FakeFileServer`, its
  own sign-in over a fake connector (`FakeSftp`, `FakeFtp`), and live ones in Docker outside the suites.
- `RemoteItem.Downloadable` is false for files without content (Dropbox Paper, Google Docs): zips list them as left
  out.

## Capabilities (`ProviderCapabilities`)

`RangedReads`, `UploadsInParts`, `MaxUploadPart`, `ServerSideCopy`, `ServerSideMove` (two flags: SFTP moves but
cannot copy), `Thumbnails`, `ChangeCursor`, `ContentHash` (a name: `dropbox`, `md5`, `sha256`; null = none; the
transfers verify with it, `ContentHashes`), `OwnTrash`, `CaseInsensitiveNames` (`RemotePaths.ComparisonOf`: paths
and rules compare by it), `UniqueNames`, `FolderDates`, `FreeSpace`, `ReadOnlyItems` (it sets `RemoteItem.ReadOnly` on
what it refuses to change: [item-access](item-access.md#connections-get-apiconnectionsidbrowse-filesproperties)).
The server sends them in `ClientConfig` and each listing; the client hides what a place can't do from them
(`atPlace`).

Checked on paper (2026-11-13) against WebDAV, SFTP and Google Drive:

| Need | Dropbox | WebDAV | SFTP | Google Drive |
|---|---|---|---|---|
| Address | path | path | path | id; names not unique in a folder |
| Listing | pages + cursor, unordered | whole folder (`PROPFIND` depth 1) | whole folder | pages, by parent id |
| Ranged read | through a temporary link | `Range` (most servers) | seek | `Range` |
| Upload | sessions, parts up to 150 MB | one `PUT` | write at offset | resumable session |
| Server-side copy / move | both | both | move only (rename) | both |
| Changes | cursor | none (`getetag` per folder) | none | page token |
| Hash | `content_hash` (its own) | sometimes | none | md5 / sha256 |
| Thumbnails | yes | no | no | yes |
| Own trash | yes | no | no | yes |
| Names | case-insensitive | server's | server's | anything, duplicates |
| Folder dates | none | yes | yes | yes |
| Files without content | Paper docs (`is_downloadable`) | none | none | Docs, Sheets |
| Sign-in | OAuth (redirect or code) | address + password | address + password or key, **host key to confirm** | OAuth |

## Errors (`RemoteErrorKind`)

`NotFound`, `Exists`, `Refused`, `CredentialsEnded` (the connection is marked needs reconnecting), `RateLimited`
(with `RetryAfter`: the gates wait it out), `TooLarge` (also storage full), `Unavailable` (any failure that may pass,
including an answer of an unexpected shape: a proxy's page), `InvalidName` (per item), `NotSupported`, `WrongOffset`
(with the provider's `Offset`, so an upload goes on from there). No provider exception crosses `IRemoteStorage`. The
routes' problem types: [connection-files](connection-files.md).

## Outbound calls (`OutboundPolicy`)

- `OutboundPolicy.CreateClient(new OutboundRule(hosts))` is the **only** maker of a provider's `HttpClient`: https
  only, hosts of the rule (`*.` wildcards) refused before any connection, redirects never followed by themselves (a
  provider following one asks again and is checked again), 10 s to connect, 60 s to start answering
  (`ConnectTimeout`, `AnswerTimeout`): a server without internet answers `Unavailable` and never holds a request.
- For hosts typed by people (WebDAV; SFTP and FTP through `AddressesOfAsync`, below): a rule without `Hosts`; the address a name resolves to is
  checked when connecting: no loopback, link-local or private ranges unless the rule's `PrivateAddresses`
  (`AllowPrivateAddresses`, configuration only). `OutboundGuard` is the handler refusing what the rule doesn't allow
  and giving up after `AnswerTimeout`, counted from the last bytes of a request's body (`OutboundBody`: a large
  `PUT` is not cut). The address check fails inside the connect callback: the provider unwraps the
  `HttpRequestException` to get its `Refused`.
- A protocol other than http (SFTP, FTP) can't use the `HttpClient`: `OutboundPolicy.AddressesOfAsync(host,
  privateAllowed)` resolves the host and answers the addresses it may connect to (`Refused` when none), and the
  provider connects to one of them, never the name; the timeouts are the same constants.
- Tests replace the transport: `new OutboundPolicy(() => handler)`. The client never names a provider's host
  (`ApiTests.WebClientHasNoExternalResources` scans the bundle and specs: dotless fake hosts in tests).

## Paths (`RemotePaths`)

- `Normalize` (null = refused) for everything a route receives: the rules of `LibraryPaths` for a remote tree (`/`
  separators, no `..`, never above the connection's root); `IsValidName` for new names; names refused by a provider
  reported per item (`InvalidName`).

## The fake

- `FakeProvider` (accounts by name; code `good:<name>` or password `secret` signs in), `FakeAccount` (`WithFile`,
  `Failing`, `Calls`, `Trash`), `FakeStorage`; `FakeStorageTests` is the behaviour a real provider must show. Suites
  use the fake; only a provider's own tests use recorded answers.
- `FakeStorage.ListAsync` pages by the last id handed out, as a provider's own cursor does: an offset cursor skipped
  the items after those deleted between two pages, so a background sync running during a delete indexed a folder
  without them (the `ConnectionWriteRouteTests` trash flake, 2026-12-06;
  `ConnectionIndexerTests.ItemsDeletedBetweenTwoPagesOfAFolderLeaveTheItemsAfterThemIndexed`).
