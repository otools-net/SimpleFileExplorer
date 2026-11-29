# SFTP

Code: `src/Sfe.Core/Connections/Sftp/` (`SftpProvider`, `SftpSignIn`, `SftpAddress`, `SftpCredentials`,
`SftpHostKeys`, `SftpHostKeyException`, `SftpKeys`, `ISftpConnector`, `SftpConnector`, `SftpSession`, `SftpErrors`)
over the shared `src/Sfe.Core/Connections/FileServers/` (`IFileServerSession`, `FileServerEntry`, `FileServerStorage`,
`FileServerTree`, `FileServerWrites`, `FileServerUploads`, `RangeStream`), `OutboundPolicy.AddressesOfAsync`. Tests:
`SftpProviderTests`, `SftpKeysTests`, `FileServerStorageTests`, `SftpStoreTests` (Sfe.Client.Tests, the shared
`FileStoreContract`), fakes `tests/Sfe.Tests/Infrastructure/Connections/FakeSftp.cs` (the connector) and
`FakeFileServer.cs` (the files); `SftpLiveTests` against real servers:
[agents/tools/sftp-check](../../tools/sftp-check/README.md). The provider contract:
[connection-providers](connection-providers.md). User docs: [SFTP](../../../docs/administration/connections.md#sftp).

**State (release 2.0 step 6.8a, 2026-11-29): done.** Sign-in by password or private key with the server's key
checked, browsing, reads in part, space, new folders, moves, renames, deletes (for good), uploads. Copies inside the
connection are transfer jobs (6.8b, [transfers](transfers.md#within-one-connection)). No thumbnails, change cursor
or content hash.

## Package and shared layer

- **SSH.NET** (`SSH.NET` 2026.0.1, MIT; brings `BouncyCastle.Cryptography`): the one maintained SFTP client for .NET,
  async calls (`ConnectAsync`, `ListDirectoryAsync`, `OpenAsync`, `RenameFileAsync`…), OpenSSH and PEM keys.
- `FileServers/` holds what a protocol of paths needs (SFTP now, FTP / FTPS in 6.8c): `IFileServerSession` is the
  protocol's calls only (absolute server paths, failures already `RemoteStorageException`s); `FileServerStorage`
  decides the rest (name placing, keep both, replace = delete then rename, recursive deletes, ranges, uploads).
- Sessions are pooled and recovered: [Sessions](#sessions-pool-and-recovery) below.

## Sessions: pool and recovery

Asked by the owner (2026-11-29): servers limit an account's sessions, and a connection lost mid-operation must not
fail it. Code: `FileServerSessionPool`, `FileServerAccount`, `FileServerLease`, `PooledSession`,
`RecoveringSession`, `ResumingReadStream`, `LeasedStream`, `MappedStream`; tests `FileServerSessionPoolTests`,
`SftpRecoveryTests` (over `FakeFileServerSession`: `FakeFileServer.DropBefore` / `DropAfter` / `DropReadAfter`).

- One pool per provider (`SftpProvider` owns it, disposed with the server: DI disposes singletons). The storage's
  session is a `RecoveringSession`: **each operation leases** a session and gives it back; a stream keeps its lease
  until disposed. Nothing is held between requests but idle sessions.
- **Reuse only for the same credentials** (`FileServerAccount.Key`: SHA-256 of the credentials' text): a connection
  never uses a session another one signed in to (another password, key or server key). **The limit is per account**
  (`name@host:port`), whatever the credentials: `Sfe:Connections:SessionsPerServer` (configuration only, default 4);
  when full, an idle session of other credentials is closed to make room, else the lease waits (`WaitLimit` = 60 s,
  then `Unavailable` "all of the server's sessions are busy").
- `OperationsPerSession`: 16 for SFTP (SSH.NET runs concurrent SFTP requests over one connection, checked live with
  8 reads at once); FTP will use 1.
- Idle sessions are closed after `IdleLimit` (2 min; a timer every minute), closed or broken ones when given back.
  `SftpConnector` sets SSH keep-alives (30 s) so a connection dropped while pooled is seen closed (`IsOpen` =
  `SftpClient.IsConnected`).
- **Recovery**: an operation failing on a session no longer open (`GiveBack` → lost) is tried **once** more on a new
  session (a second loss fails, `Unavailable`). Changes check first whether the lost try was done: `CreateFolder`
  (a folder there), `Rename` (source gone and target there), deletes (gone), so nothing is done twice. A session that
  answered `Unavailable` (a timeout) but is still open is closed, not reused, and the operation not retried (the
  wait was already a minute). The server's own errors keep the session.
- Reads (`ResumingReadStream`) reopen where they stopped on a lost connection, at most 3 times per stream. Writes
  can't be replayed (`LeasedStream` only gives the lease back): opening is retried, a part cut while writing fails
  and the next part finds the file's length (`WrongOffset`).
- `MappedStream` turns a protocol stream's exceptions (SSH.NET's) into `RemoteStorageException`s.
- The sign-in (`BeginSignInAsync`) connects directly, never through the pool: it is the credentials' check.

## Sign-in and the server's key

- Two methods: `Password` (address, name, password, `hostKey`) and `Key` (address, name, `key`, `passphrase`,
  `hostKey`). Both in one step: no `next` step, no client change.
- **The server's key**, trust on first use made explicit: the first try has no `hostKey`, `SftpConnector` refuses
  the key in `HostKeyReceived` (`CanTrust = false`, so SSH.NET stops before authenticating: no password sent) and
  throws `SftpHostKeyException(seen)`; `SftpProvider` answers `Refused` with `SftpHostKeys.Unchecked`: "make sure
  ssh-ed25519 SHA256:… is the server's own…, then copy it into “Server's key”". The form shows that problem; the
  person copies it into the field and continues. `SftpHostKeys.Normalize` takes the fingerprint out of what is
  pasted (type before it, padding, a sentence's `.` or `,` after it).
- The fingerprint kept (`SftpCredentials.HostKey`, `SHA256:` + unpadded base64, as `ssh-keygen -l` shows it) is
  compared at each connection; another one = `CredentialsEnded` with `SftpHostKeys.Changed` (the connection asks to
  be signed in to again; its form shows the new key).
- The address (`SftpAddress.Parse`): `host`, `host:port`, `[v6]:port`, `sftp://host:port/folder`; no user info or
  query. The folder typed must be a folder (else `Refused`); none = the account's home (`SftpClient.WorkingDirectory`
  at the sign-in), kept as `SftpCredentials.Folder`, so a root path is below it.
- The password is also offered as keyboard-interactive (servers often take only that one).
- A pasted key loses its lines in the one-line field: `SftpKeys.Normalize` rebuilds them from the armour (64-character
  lines, an old encrypted PEM's two header lines kept). The key and its passphrase are kept in the credentials.
- Credentials JSON (protected as every connection's): `host`, `port`, `name`, `password` or `key` + `passphrase`,
  `hostKey`, `folder`. Account shown `name on host[:port]`, id `name@host[:port]`.

## Addresses

- `OutboundPolicy.AddressesOfAsync(host, privateAllowed)`: the host resolved by SFE, its public addresses (all with
  `AllowPrivateAddresses`), `Refused` when none; SSH.NET connects to an address, never the name (no rebinding).
  `SftpConnector` tries each in turn when one doesn't answer (`localhost` gives `::1` first while Docker listens on
  127.0.0.1 only: found by the live check).
- Timeouts: `ConnectionInfo.Timeout` = `OutboundPolicy.ConnectTimeout` (10 s), `OperationTimeout` = `AnswerTimeout`.

## Files (`SftpSession`, `FileServerStorage`)

- Listings whole (one `ListDirectoryAsync`), `.` and `..` left out. A link is listed as a link by SFTP: it is shown
  as what it points at (a folder when it lists, else a file when it opens, else left out) with `IsLink`, and deleted
  as a link (`DeleteFileAsync`), never what it points at.
- Reads: `OpenAsync` + `Seek` to the range's start; `RangeStream` stops at its end.
- Uploads written on the server as they come (`UploadsInParts`, no `MaxUploadPart`): `Begin` makes the folders and an
  empty `name.1a2b3c4d.sfe-partial` (its path is the upload's id, checked to be one on each call); `Append` checks the
  partial file's length (`WrongOffset` with it), opens it at the offset (`FileMode.Open`, write) and writes;
  `Finish` checks the length, places the name, renames and sets the uploader's date (`SetAttributes`; refused =
  kept as is). An upload given up leaves its partial file (as Google Drive's).
- Renames refuse a taken name on SFTP v3: `Replace` deletes the file there first (not atomic).
- `SpaceAsync`: `statvfs@openssh.com` (OpenSSH: the disk; SFTPGo: its quota or the disk), null when not answered.
- Errors (`SftpErrors`): path not found `NotFound`; permission denied, other SFTP statuses `Refused`; authentication
  `CredentialsEnded` (at the sign-in: "refused the name, password or key"); timeouts, sockets, closed connections
  `Unavailable`.

## Real servers (`SftpLiveTests`)

- `agents/tools/sftp-check/run.sh`: OpenSSH (`atmoz/sftp:alpine`, chroot: the account's folder is `/files`) and
  SFTPGo (`drakkan/sftpgo:v2.7.6-alpine-slim`, account from a `users.json` the script writes); password and an
  ed25519 key with a passphrase; the sign-in done the person's way (key read from the first refusal); 8 reads at once
  over the pool; the server's container restarted under a kept session (`SFE_TEST_SFTP_CONTAINER`,
  `LiveSftpServers.RestartAsync` waits for its `SSH-` greeting). 8 tests each, about 2 minutes per server. Inconclusive without `SFE_TEST_SFTP_ADDRESS`: never in CI.
- rclone's `serve sftp` was tried first and dropped: without `--vfs-cache-mode writes` it refuses a write at an offset
  ("Illegal seek", now answered "doesn't let a file be written in parts"); with it, a file written in several opens
  reads back wrong or short. Said in the user docs.
