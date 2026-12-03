# WebDAV

Code: `src/Sfe.Core/Connections/WebDav/` (`WebDavProvider`, `WebDavCredentials`, `WebDavApi`, `WebDavMultiStatus`,
`WebDavErrors`, `WebDavStorage`, `WebDavWrites`, `WebDavUploads`), `Connections/Uploading/SpooledUploads`,
`Connections/Outbound/OutboundBody`. Tests: `WebDavProviderTests`, `WebDavStorageTests`, `WebDavWriteTests`,
`SpooledUploadsTests`, `WebDavStoreTests` (Sfe.Client.Tests, the shared `FileStoreContract`), transport
`tests/Sfe.Tests/Infrastructure/Connections/FakeWebDav.cs` (+ `.Writes.cs`). Manual check list:
[agents/tools/webdav-check](../../tools/webdav-check/README.md). The provider contract:
[connection-providers](connection-providers.md). User docs: [WebDAV](../../../docs/administration/connections.md#webdav).

**State (release 2.0 step 6.6, 2026-11-29): done.** Sign-in, browsing, reads in part, space, new folders, moves,
renames, copies, deletes (for good), uploads. No thumbnails, no change cursor, no content hash. Not done: the
transfer dialog's warning that a replace or a moved source on a connection without a trash can't be undone
(6.2's default; the delete dialog says it already).

## No package

- Plain `HttpClient` over the client of `OutboundPolicy`, `XmlReader` for the answers (chosen 2026-11-29): the
  methods SFE needs are six (`PROPFIND`, `GET`, `PUT`, `MKCOL`, `MOVE`, `COPY`, `DELETE`) and the answer one shape
  (`207 Multi-Status`); a package (WebDav.Client) would add its own parsing and still need the address and redirect
  rules below.
- Kind `webdav`, no `ProviderApp`: nothing is set up on the server; `TestAsync` says so. Nextcloud is a kind of its
  own on the same code ([nextcloud](nextcloud.md)): `WebDavCredentials.Server` set makes `WebDavApi` ask its
  properties (`oc:fileid`, `oc:permissions`, `nc:has-preview`) and `WebDavStorage` take its previews.

## Sign-in and credentials

- One method, `Password`, with fields `address` (type `Address`), `name`, `password` (`Secret`). `BeginSignInAsync`
  answers the grant at once after a `PROPFIND` depth 0 of the address: 401 → "refused the name or password",
  nothing there → "no folder at that address", a file → "a file's, not a folder's" (all `Refused`, shown by the form).
- The address (`WebDavCredentials.AddressOf`): absolute, **https only**, no user info, no query or fragment; checked
  before any call. A name with `:` is refused (Basic can't carry it).
- Credentials kept (protected as every connection's): JSON `{ address, name, password }`; unreadable → `CredentialsEnded`.
  Account shown `name on host`, account id `name@address`.
- Sent as HTTP **Basic** on every request (no Digest: servers over https take Basic).

## Addresses and outbound rule

- `WebDavProvider.RuleOf(options)`: `OutboundRule([], AllowPrivateAddresses)`: any host, the address it resolves to
  checked when connecting (no loopback, private, link-local unless `Sfe:Connections:AllowPrivateAddresses`). A NAS
  on the home network needs that setting **and** a certificate the server trusts. The refusal from the connect
  callback comes wrapped in an `HttpRequestException`: `WebDavErrors.Map` unwraps it (`Refused`, its message).
- `ConnectionOptions.AllowPrivateAddresses`' comment says "a Local server allows it without this": **not built**
  (nothing reads the mode there); only the setting allows it.
- Paths: names escaped one by one (`Uri.EscapeDataString`), folders addressed with a trailing `/` when known (MKCOL,
  MOVE/COPY/DELETE of a folder). A redirect is followed **once and only** to the same address plus `/` (Apache's
  mod_dav answers a folder asked without it with 301); any other 3xx is `Unavailable`.
- `href`s are decoded and taken from the connection's address (`WebDavMultiStatus`); one outside it, or with empty,
  `.` or `..` names, is left out; a listing keeps only the folder's direct children (an `%2F` in a name would make a
  deeper path: left out).

## Reads

- `ListAsync`: one `PROPFIND` depth 1 asking `resourcetype`, `getcontentlength`, `getlastmodified`, read one
  `response` at a time (`XmlReader` + `XNode.ReadFromAsync`; DTDs prohibited); one page, no cursor. A folder of
  100,000 items is one answer: the listing snapshot holds it as for any provider.
- `OpenReadAsync`: `GET` with `Range`; 206 → the range from `Content-Range`, 200 → the whole file (a server ignoring
  ranges).
- `SpaceAsync`: `quota-used-bytes` / `quota-available-bytes` (RFC 4331) of the root folder; null when not told, no
  total when the bytes left are negative (Nextcloud's "unlimited").
- No ids (`RemoteItem.Id` null): folder rules and the index go by paths.

## Writes

- Names placed by SFE before writing (`WebDavWrites.PlaceAsync`): taken → `Exists`; `KeepBoth` lists the folder once
  and picks the first `FileNames.KeepBothNames` free (case ignored, to be safe on any server); `Replace` only a file
  over a file, sent with `Overwrite: T` (every other write says `F`).
- `MKCOL` 405 = something there (`Exists`); 409 = the folder above missing (`NotFound`, as for `PUT`, `MOVE`, `COPY`).
- `COPY` sends `Depth: infinity`; a folder into itself is refused before any call; a rename changing only the case
  skips the clash check.
- `DELETE` is **for good** (`OwnTrash` false, [connection-trash](connection-trash.md)); a 207 answer (some items
  left) is `Refused`; the connection's top is never deleted or moved.

## Uploads (`SpooledUploads`)

- WebDAV takes a file in one `PUT`: the parts wait in `connection-spools/{id}.part` beside the setup code (owner-only
  folder), the id being the upload's session, so an upload goes on after a restart. `UploadsInParts` is true (its
  meaning now includes this), no `MaxUploadPart`.
- `Begin` checks the free space of that disk (`TooLarge` when the file wouldn't fit) and removes `.part` files idle
  for `RemoteUploads.IdleLimit` (24 h: their records are dropped then too). `Append` checks the offset
  (`WrongOffset` with the length held) and cuts a part written halfway back off.
- `Finish`: all bytes there (else `Refused`), folders missing on the way made (`EnsureFolderAsync`), the name placed,
  then `PUT` with `If-None-Match: *` unless replacing (412 → `Exists`) and `X-OC-MTime` (the uploader's date: kept by
  Nextcloud / ownCloud, ignored elsewhere). The parts are dropped only after the `PUT` succeeded: a refused one can
  be finished again.
- `OutboundBody` (all providers): the guard's `AnswerTimeout` counts from the last bytes of a request's body, so a
  `PUT` of several GB isn't cut after 60 s; a server silent once it has the body is still given up on.

## Errors (`WebDavErrors`)

401 `CredentialsEnded`; 403, 423, other 4xx `Refused`; 404, 410 `NotFound`; 409 `NotFound`; 412 `Exists`; 413, 507
`TooLarge`; 429 `RateLimited` (and 503) with `Retry-After`; 3xx, 5xx `Unavailable`; network failures, cut or
malformed XML `Unavailable`. Messages name the status, never the address, name or password.

## Real servers (`WebDavLiveTests`)

- `agents/tools/webdav-check/run.sh` runs them against Apache mod_dav and rclone in Docker
  ([README](../../tools/webdav-check/README.md)); inconclusive without `SFE_TEST_WEBDAV_ADDRESS`, so never in CI.
- Learnt from them: a `MKCOL` over a folder may answer `201` (rclone): `CreateFolderAsync` asks with a
  `PROPFIND` first; Apache's redirect writes escapes in lower case: `WebDavApi` compares the decoded paths and
  resends to its own spelling.

## The fake (`FakeWebDav`)

- Address `https://nas.example/remote/dav/`, name `ann`, password with a space and a `:`; `Credentials()` gives the
  JSON kept. Items by decoded path; `Failures` by path, `RedirectsFolders` (Apache's way: lower-case escapes),
  `MakesFoldersTwice` (rclone's `201`), `ServesRanges`, `Quota`; `Sent(method)`.
- `WebDavStoreTests` connects with `TokenServer.ConnectAsync(…, credentials: FakeWebDav.Credentials())`.
