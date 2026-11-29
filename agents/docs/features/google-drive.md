# Google Drive

Code: `src/Sfe.Core/Connections/GoogleDrive/` (`GoogleDriveProvider`, `GoogleOAuth`, `GoogleAccessTokens`,
`GoogleDriveApi`, `GoogleDriveErrors`, `GoogleDriveModels`, `DrivePaths`, `DriveNames`, `DriveFolderIds`,
`DriveListCursor`, `DriveWrites`, `DriveUploads`, `GoogleDriveStorage`). Tests: `GoogleDriveProviderTests`,
`GoogleDriveStorageTests`, `GoogleDriveWriteTests`, `ConnectionProviderRouteTests` (`GoogleDrive…`),
`GoogleDriveStoreTests` (Sfe.Client.Tests, the shared `FileStoreContract`), transport
`tests/Sfe.Tests/Infrastructure/Connections/FakeGoogleDrive.cs` (+ `.Writes.cs`).
Manual check list: [agents/tools/google-drive-check](../../tools/google-drive-check/README.md). The provider
contract: [connection-providers](connection-providers.md). User docs: [Google
Drive](../../../docs/administration/connections.md#google-drive).

**State (release 2.0 step 6.5b, 2026-11-29): reads and writes.** Sign-in, browsing (My Drive, shared drives),
item, content whole or in part, space (6.5a); new folders, moves, renames, copies, deletes, uploads (6.5b).
Thumbnails, the index's change cursor and Google Docs exported (6.5c) throw `NotSupported`; the capabilities say so
(no thumbnails, no change cursor), so the index lists folder by folder without following changes.

## No SDK

- Plain REST v3 with `System.Text.Json` over the client of `OutboundPolicy` (chosen 2026-11-29): the official
  `Google.Apis.Drive.v3` needs `Google.Apis.Auth`, which brings `System.Management` and its own credential flows,
  data stores and HTTP factory, all to be bypassed; the calls SFE needs are a few JSON endpoints.
- Rule hosts: `oauth2.googleapis.com` (token), `www.googleapis.com` (API, content, later uploads). The browser alone
  goes to `accounts.google.com` (consent).
- Kind `google-drive` (settings `connections.google-drive.clientId`, configuration `Sfe:Connections:google-drive:…`,
  schema `GoogleDriveSettings`).

## Client ID, secret and sign-in

- The administrator makes a Google Cloud project, enables the Drive API, sets up the consent screen (scope
  `https://www.googleapis.com/auth/drive`) and an OAuth client of type **Web application** with the return address.
- `ProviderApp` field `clientId` (pattern `…\.apps\.googleusercontent\.com`), secret `clientSecret` with
  **`SecretRequired`**: Google's token endpoint always wants it, so `SignInMethods` is empty without both. The flag is
  answered as `appSecretRequired` (setup page: "Required: … isn't offered without it."); the add-a-connection wizard
  doesn't offer such a kind to set up on the way while its secret isn't set (it types no secrets).
- Redirect only: Google ended the copy-a-code ("out of band") flow in 2022. Redirect addresses must be `https` or
  `http://localhost`.
- PKCE S256 (`GoogleOAuth.NewVerifier`, kept as the step's `Pending`), `access_type=offline` and `prompt=consent`
  (else Google answers a refresh token only at the first consent).
- The grant: the refresh token, `about.user.emailAddress`, `about.user.permissionId` (the account's id).
- An app left in **Testing** has its refresh tokens ended after 7 days (`invalid_grant`: the connection asks to sign
  in again); published but not verified, the consent page warns. In the user docs.
- **Test** refreshes the token `sfe-test`: `invalid_grant` = the client is known (ok), `invalid_client` = ID or
  secret refused.

## Access tokens (`GoogleAccessTokens`)

- One hour long; kept for the whole server by a SHA-256 of the refresh token (never the token as a key), given up two
  minutes early, at most 1000. A 401 from the API drops it and the call is tried once more with a fresh one; a
  refused refresh is `CredentialsEnded`.
- `invalid_client` / `unauthorized_client` are `Refused`, not `CredentialsEnded`: the app's settings, not the account
  (reconnecting wouldn't help).

## Tree and paths (`DrivePaths`)

- Drive addresses by id; SFE's routes by path. Top: `My Drive` (query id `root`) and `Shared drives` (always shown,
  empty without any; `drives.list`, every page), both read-only. A connection's root folder is a path in that tree
  (`My Drive/Photos`).
- A path is resolved part by part with `'<parent>' in parents and name = '<name>' and trashed = false` (`\` and `'`
  escaped), the answers compared again ordinally (Drive's comparison is its own). Inside a shared drive the queries
  name it (`corpora=drive&driveId=`); always `supportsAllDrives` and `includeItemsFromAllDrives`.
- Folders found are kept by account and path (`DriveFolderIds`: two minutes, at most 10,000): a deep path is one
  query when its folder was seen. A folder renamed or moved at Google opens at its old path until then.
- My Drive's real id differs from `root`: an item's `parents` holds the real one (fetched with `files/root` where it
  matters).

## Names (`DriveNames`)

- A folder may hold several items of one name, and a name may hold `/`. Items sharing a name are shown with the
  shortest start of their id telling them apart (at least 6), before the extension: `Report [~1aB3cD].pdf`. A name a
  path can't hold (`/`, `\`, control characters, `.`, `..`, empty) is shown with look-alikes (`∕`, `⧵`, `�`) and the
  whole id; such a path is opened by `files/<id>`, checked to be in the folder of the path (else a path could reach a
  file of another folder past its folder rules) and to show the same name.
- A plain name matching several items is none (null, `NotFound`): never one of them at random.
- Listing pages are by name (`orderBy=name`, 1000 items); the last run of close names (`RunKey`: upper case, accents
  removed) waits in the cursor (`DriveListCursor`: Drive's page token plus those items, base64url JSON) for the next
  page, so items of one name are always in one page and marked alike.

## Items

- Size and `md5Checksum` (capability `ContentHash = "md5"`) for files with content; `modifiedTime` for files and
  folders (`FolderDates`). Google's own types (`application/vnd.google-apps.*`: Docs, Sheets, shortcuts…) are
  `Downloadable = false`, no size; reading one is `Refused`.
- `ReadOnly` from `capabilities.canEdit` (files) and `canAddChildren` (folders, shared drives).
- Content: `files/<id>?alt=media` with a `Range` header, 206 with `Content-Range`.
- Space: `about.storageQuota` (`limit` absent = no limit: `Total` null).

## Writes (`DriveWrites`)

- Paths from the top of the tree; the connection's own top folder (relative `""`) is never changed (`NotFound`, as
  Dropbox), nor My Drive, a shared drive or what is above them (`Refused`, before any call).
- New folder: `POST files` with the folder type and the parent's **real** id (`DrivePaths.RealIdAsync`: My Drive is
  `root` in queries only). Move / rename: one `PATCH` with `name`, and `addParents` + `removeParents` (every
  current parent) only when the folder changes: Drive refuses a second parent. Delete: `PATCH {trashed: true}`
  (`OwnTrash`). Copy: `files/<id>/copy` with name and parent; a folder is made again and copied item by item,
  page after page (Drive has no folder copy; a child copied without a name would be "Copy of …").
- **Names checked by SFE** (`PlaceAsync`): Drive takes duplicates, so before writing, the real names of the
  destination folder are asked (`DrivePaths.NamedAsync`, the item itself left out): `Fail` → `Exists`; `KeepBoth`
  → `FileNames.KeepBothNames` (`a (2).txt`), each candidate asked; `Replace` → the files of that name trashed
  first, never a folder (`Exists`). So an item SFE writes never shares its name and is shown by it.
- An item keeping its shown name (a duplicate `Report [~1aB3cD].pdf` moved or copied elsewhere) keeps its **real**
  name; moved onto itself it is answered as it is (`GetAsync`).
- The folders kept by path (`DriveFolderIds`) are forgotten for what moves, is renamed or trashed (`ForgetTree`,
  a walk over at most 10,000); a new folder is kept.

## Uploads (`DriveUploads`)

- `BeginUploadAsync(path, length)` (the interface takes both since 6.5b: Drive's resumable sessions need the folder
  and the length at the start): the missing folders are made, then `POST upload/drive/v3/files?uploadType=resumable`
  with `{name, parents}` and `X-Upload-Content-Length`; the session SFE keeps is `"<length> <Location>"` (the
  address only Google's: `https://www.googleapis.com/upload/drive/v3/`, checked at each use).
- The file is created under a partial name (`name.1a2b3c4d.sfe-partial`) in its folder **with its last byte**;
  `FinishUploadAsync` asks the session (`PUT`, `Content-Range: bytes */<length>`: an empty file is made by it),
  then names, places (`PlaceAsync` with the choice) and dates (`modifiedTime`) it with one `PATCH`.
- Parts: `PUT` with `Content-Range: bytes a-b/<length>`; each but the last a multiple of 256 KiB (refused before
  sending otherwise; the web client's chunks, 8 MiB halved down to 256 KiB, and `MaxUploadPart` 16 MiB are).
  Answered 308 with `Range: bytes=0-N` until the last; Drive holding another length than the part's end is
  `WrongOffset` with what it has (no `Range` = 0). `SendAnyAsync` gives the 308 back (`SendAsync` throws on it).
- Known gap: an upload given up after its last part (the clash question answered Skip, the upload removed) leaves
  its `.sfe-partial` file in Drive (SFE has no call to drop a session). In the user docs.
- Not checked against Google yet (no live tests): that asking a finished session again answers the file (a finish
  retried after `Exists`), and `bytes */0` making an empty file. The manual check list covers both.

## Errors (`GoogleDriveErrors`)

- 401 `CredentialsEnded` (after the retry), 429 and `rateLimitExceeded` / `userRateLimitExceeded` `RateLimited`
  (`Retry-After`, else 1 s), `storageQuotaExceeded` `TooLarge`, 404 `NotFound`, 400 / 403 / 416 `Refused`, else
  `Unavailable`; network failures and answers that aren't the JSON expected `Unavailable`. Messages name the status
  and reason only.

## Tests

- `FakeGoogleDrive` is a small Drive in memory (token endpoint, `about`, `drives`, `files` queries of the shapes SFE
  sends, `files/<id>`, content with ranges; access tokens change at each refresh, so a stale one gets 401; `PageSize`
  to cut pages; `Failures` by path). No test calls Google.
- The fake's writes: `POST files`, `PATCH` (a second parent refused: `cannotAddParent`), copies of files only
  (`cannotCopyFile` for a folder, "Copy of …" without a name), trashed items (and what is in a trashed folder) left
  out of queries, resumable sessions (unaligned parts refused, parts elsewhere not kept). Helpers `ChildrenOf`,
  `IdOf`, `TextOf`, `IsTrashed`; `root` as a parent is My Drive's id.
- `GoogleDriveStoreTests` runs `FileStoreContract` through the server's routes: `TokenServer.StartAsync` takes any
  `IConnectionProvider` (replacing the server's own of its type) and `ConnectAsync` a kind and a root
  (`My Drive`); the client ID and secret come from the configuration.
