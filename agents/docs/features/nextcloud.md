# Nextcloud

Code: `src/Sfe.Core/Connections/Nextcloud/` (`NextcloudProvider`, `NextcloudAccount`, `NextcloudPreviews`,
`NextcloudPermissions`) on top of `Connections/WebDav/` ([webdav](webdav.md): `WebDavStorage`, `WebDavApi`,
`WebDavWrites`, `WebDavUploads`). Tests: `NextcloudProviderTests`, `NextcloudStorageTests`, `NextcloudStoreTests`
(Sfe.Client.Tests, the shared `FileStoreContract`), `NextcloudLiveTests` and `WebDavLiveTests` against a real one
(`agents/tools/nextcloud-check/run.sh`), the fake `FakeWebDav.Nextcloud()` (`FakeWebDav.Nextcloud.cs`). User docs:
[Nextcloud](../../../docs/administration/connections.md#nextcloud).

**State (release 2.0 step 6.7, 2026-11-29): done.** Everything WebDAV does, plus ids, permissions, previews and its
trash. No change cursor, no content hash, uploads spooled as for WebDAV.

## A kind of its own on the WebDAV code

- Kind `nextcloud`, no `ProviderApp` (nothing set up on the server). Same outbound rule as WebDAV
  (`WebDavProvider.RuleOf`: any host, private addresses only with `AllowPrivateAddresses`), https only.
- Its credentials are `WebDavCredentials` with `Server` set (the Nextcloud's address, ending in `/`; written only
  when set, so WebDAV's JSON is unchanged). `Address` is the account's files: `{server}remote.php/dav/files/{id}/`.
  `IsNextcloud` (= `Server` set) makes `WebDavApi` ask the extra properties; `Open` refuses credentials without it
  (`CredentialsEnded`).
- A plain WebDAV connection to a Nextcloud keeps working as before (no ids, no previews, deletes still go to its
  trash: that is the server's doing); nothing migrates it to the new kind.

## Sign-in (`NextcloudAccount`)

- Fields: `address`, `name`, `password` (labelled **App password**). The address may be any of the server's:
  `NextcloudAccount.ServerOf` cuts the path where Nextcloud's own start (`index.php`, `remote.php`, `public.php`,
  `ocs`, `apps`, `login`, `settings`) and drops query and fragment, so an address copied from the browser
  (`…/apps/files/?dir=/x`) works; a subfolder install (`https://host/cloud/`) keeps its folder.
- `GET ocs/v2.php/cloud/user?format=json` (`OCS-APIRequest: true`, Basic) gives the account's **id** (the files'
  address names it; the login may be an email) and display name: 401 → "refused the name or password (with
  two-step sign-in, use an app password)", anything else not JSON with `ocs.data.id` → "No Nextcloud answered at that
  address". Then a `PROPFIND` depth 0 of the files' folder (`WebDavProvider.CheckFolderAsync`).
- Account shown `{display name} on {host}`, account id `{id}@{server}`.
- **Login Flow v2** (Nextcloud makes the app password itself) is not built: it polls the server until the person
  has allowed SFE in a browser tab, which no `SignInKind` does yet (`OAuthCode` waits for a typed code). Typing an
  app password made in Personal settings › Security is the way for now.

## Properties: ids and permissions

- `PROPFIND`s ask `oc:fileid`, `oc:permissions`, `nc:has-preview` besides WebDAV's (`xmlns:oc`
  `http://owncloud.org/ns`, `xmlns:nc` `http://nextcloud.org/ns`, declared on every request: harmless for others).
- `oc:fileid` is `RemoteItem.Id`: kept by moves and renames, new for copies (checked on Nextcloud 31). The index
  and folder rules use it as every provider id ([connection-index](connection-index.md)).
- `oc:permissions` letters (`NextcloudPermissions`): a folder without `C` and `K` (no new files, no new folders) or
  a file without `W` is `ReadOnly` (`ReadOnlyItems` on). Shared for viewing only: `SGD` or similar. Letters missing
  (not told) = not read only.

## Previews (`NextcloudPreviews`)

- `GET {server}index.php/core/preview?fileId={id}&x={size}&y={size}&a=1` signed in with Basic (works with an app
  password, checked live); size clamped to 16–2048. Asked only for a file whose `nc:has-preview` isn't `false`.
- 200 with an `image/*` type up to 4 MB → the bytes; 404, 403, other 4xx, a redirect, another type → null (none).
  401 → `CredentialsEnded`, 5xx → `Unavailable`.
- Nextcloud previews text files and Markdown too (the live check found it), not only pictures, videos and PDFs:
  which types depends on its `enabledPreviewProviders`.
- No media size or length with them (`RemoteThumbnail.Media` null): Nextcloud tells photo sizes only through its
  metadata properties (`nc:metadata-photos-size`, NC 28+), not asked.

## Trash, uploads, changes

- `DELETE` goes to its trashbin (`OwnTrash` true, [connection-trash](connection-trash.md)) when the app is on;
  retention is the server's.
- Uploads: as WebDAV (`SpooledUploads`, one `PUT` with `X-OC-MTime`, the date kept). Nextcloud's own chunked
  uploads (`remote.php/dav/uploads/{id}/…`, then a `MOVE` of `.file`) would spare the SFE disk and go through
  proxies limiting a request's size; not built (2026-11-29): a candidate if large uploads meet such a limit.
- No change cursor (Nextcloud has no files changes API over WebDAV): every sync lists every folder.
- No `ContentHash`: `oc:checksums` holds only what clients sent with their uploads (mostly empty, of mixed kinds).

## The fake (`FakeWebDav.Nextcloud()`)

- Installed at `https://nas.example/cloud/`, login `ann`, id `Ann K` (a space: the files' address is escaped),
  display name `Ann Kay`; `NextcloudCredentials()` gives the JSON kept.
- Answers the OCS user route and `index.php/core/preview` (bytes `preview of {path} at {x}`, `image/png`; for
  `.jpg` / `.png` only; `RefusesPreviews`), ids from `IdOf` (moves keep them, copies get new ones), `Permissions`
  by path, deletes listed in `Trashed`. Its own properties are told only when asked (as a real one).

## Real server (`agents/tools/nextcloud-check/`)

- `run.sh` starts `nextcloud:31-apache` with SQLite over https (the WebDAV check's certificate), makes an app
  password (`occ user:auth-tokens:add`) and a second account `bob`, then runs `WebDavLiveTests` and
  `NextcloudLiveTests` with `SFE_TEST_WEBDAV_KIND=nextcloud` ([README](../../tools/nextcloud-check/README.md)).
- Both live classes are `[DoNotParallelize]`: Nextcloud on SQLite answers "database is locked" (and then
  "Wrong path" on a share) when tests run at once.
