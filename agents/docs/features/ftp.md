# FTP / FTPS

Code: `src/Sfe.Core/Connections/Ftp/` (`FtpProvider`, `FtpSignIn`, `FtpAddress`, `FtpSecurity`, `FtpCredentials`,
`FtpCertificates`, `FtpCertificateException`, `IFtpConnector`, `FtpConnector`, `FtpSession`, `FtpTransferStream`,
`FtpErrors`) over the shared `src/Sfe.Core/Connections/FileServers/` ([sftp](sftp.md#package-and-shared-layer):
`FileServerStorage`, the session pool and recovery; `FileServerSignIn` checks the folder typed, for both).
`SignInFieldType.Check` (the "Plain FTP" box; client `connect.dialog.html`). Tests: `FtpProviderTests`,
`FtpCertificatesTests`, `FtpStoreTests` (Sfe.Client.Tests, the shared `FileStoreContract`), fake
`tests/Sfe.Tests/Infrastructure/Connections/FakeFtp.cs` (the connector; files in `FakeFileServer`); `FtpLiveTests`
against real servers: [agents/tools/ftp-check](../../tools/ftp-check/README.md). The provider contract:
[connection-providers](connection-providers.md). User docs: [FTP](../../../docs/administration/connections.md#ftp).

**State (release 2.0 step 6.8c, 2026-11-29): done.** Sign-in by name and password over explicit TLS (default),
implicit TLS (`ftps://`) or plain FTP (ticked), browsing, reads in part, new folders, moves, renames, deletes (for
good), uploads at offsets, dates set. Copies inside are transfer jobs ([transfers](transfers.md#within-one-connection)).
No thumbnails, change cursor, content hash or space.

## Package

- **FluentFTP** 55.1.0 (MIT, no dependency): `AsyncFtpClient`, MLSD with `LIST` parsing as the fallback, TLS on the
  control and data connections, `REST` reads, `APPE`. Chosen over the protocol by hand (TLS on data connections,
  listing formats of old servers).
- Config (`FtpConnector.ConfigOf`): `SelfConnectMode = Never` (FluentFTP must not reconnect behind
  `RecoveringSession`), `SanitizeMode = Throw` with `SanitizeUrlEncoding = false` (it refused `50% été` as "URL
  encoded": FTP never decodes names; found by the live check), `TimeConversion = UTC`, timeouts `OutboundPolicy`'s.

## Sign-in and the certificate

- One method, `Password`: address, name, password, `certificate`, `plain` (a `Check` field: the client sends `true`
  ticked, `""` unticked). All in one step.
- `FtpAddress.Parse`: `host`, `host:port`, `[v6]:port`, `ftp://host:port/folder` (explicit TLS, port 21),
  `ftps://host/folder` (implicit TLS, port 990); `?` and `#` refused (.NET reads them as part of an `ftp://` path).
  Plain with an `ftps://` address is refused.
- **Certificates:** one the system trusts for the **name typed** is taken as is (renewals too; nothing kept). SFE
  connects to the address it resolved, so `SslPolicyErrors.RemoteCertificateNameMismatch` is ignored and the name
  checked with `X509Certificate2.MatchesHostname` against the host typed (`FtpCertificates.Trusts`, `Names`). Else the
  first try is refused in `ValidateCertificate` (no name or password sent) and `FtpProvider` answers `Refused` with
  the fingerprint (`SHA256:` + hex pairs, as `openssl x509 -fingerprint -sha256`); typed back into "Server's
  certificate" (`FtpCertificates.Normalize`: any case, colons, `Fingerprint=`), it is kept in
  `FtpCredentials.Certificate` and compared at each connection; another untrusted one = `CredentialsEnded` with
  `FtpCertificates.Changed`. Data connections: FluentFTP compares their certificate with the control one's, else asks
  the same handler.
- No SNI name is sent (FluentFTP's TLS target is the address connected to): a server choosing its certificate by name
  shows its default one.
- A server refusing `AUTH TLS` (`FtpSecurityNotAvailableException`) = `Refused` `FtpErrors.NoTls`, telling of the box.
- Credentials JSON: `host`, `port`, `security` (`explicit` / `implicit` / `plain`), `name`, `password`,
  `certificate`, `folder`. Account `name on host[:port]`, id `name@host[:port]` (port shown when not the mode's usual).

## Sessions and data connections

- `OperationsPerSession` = 1 (one command at a time on a control connection); the pool and recovery are SFTP's
  ([sessions](sftp.md#sessions-pool-and-recovery)), `SessionsPerServer` per account.
- Passive only, never to the address a server tells: `EPSV` when `FEAT` lists it, else `PASVEX` (PASV's port, the
  control connection's address). No active mode.
- `FtpSession` marks itself broken (`IsOpen` false, dropped by the pool) after an `Unavailable` failure, and after a
  read disposed before its end: FTP can't stop a download without `ABOR` games, so a ranged read (a video seeking)
  costs a new session. A read to its end reads the `226` (`FtpDataStream.CloseAsync`, called by
  `FtpTransferStream`: FluentFTP's `Dispose` doesn't read it); a write's close reads its reply and a refusal there
  (`552`) fails the write but keeps the session.

## Files (`FtpSession`)

- Listings: `GetListing` (MLSD or LIST); `.`/`..` left out; a link (`FtpObjectType.Link`) followed: a folder when
  `CWD` works, else a file when `SIZE` answers, else left out; `IsLink` set.
- An item: `MLST` (`GetObjectInfo`) when the server has it; else (vsftpd) a folder when `CWD` works, a file by `SIZE`
  and `MDTM`: never a listing of its folder. Without `MLST`, a folder is a link when `PWD` after the `CWD` names
  another path (servers resolve links), so deleting it deletes the link, never what is in it. `CWD` back to the
  home after.
- `MKD`, `RMD`, `DELE` sent with `Execute` (paths refused with `\r`, `\n`, `\0`); renames `RNFR`/`RNTO`.
- Uploads (`FileServerUploads`): `STOR` at 0, `APPE` further on (the storage checks the partial file's length
  first, so an append is at the right offset).
- Dates: `MFMT`, else `MDTM` with a date (vsftpd); FluentFTP drops the reply, so a refusal is silent. Neither:
  `NotSupported`, ignored by uploads.
- Space: none (no standard command; `AVBL` tells the free space only): `FreeSpace` false.
- Errors (`FtpErrors`): `530` / `FtpAuthenticationException` `CredentialsEnded`; `550`/`450` `NotFound` when the
  server's words say missing, else `Refused` with them; `421`/`425`/`426`, timeouts, sockets `Unavailable`;
  `452`/`552` "no room".

## Real servers (`FtpLiveTests`)

- `agents/tools/ftp-check/run.sh`: SFTPGo (`drakkan/sftpgo:v2.7.6-alpine-slim`) on three ports (explicit TLS
  required, implicit, TLS optional for the plain run) and vsftpd (`delfer/alpine-ftp-server`, no MLST, TLS required);
  a self-signed certificate for `localhost` made by openssl (the person's way: fingerprint read from the first
  refusal, typed back). 7 tests per server (8 ranged reads at once over the pool, a container restarted under a kept
  session, names with `%` `#` accents and emoji, uploads in parts with the date, moves and clashes, deletes): all pass
  on the four (2026-11-29), about 2 minutes each with the build. Inconclusive without `SFE_TEST_FTP_ADDRESS`: never in CI.
- vsftpd's `USERS` can't hold a password with a space: its run uses `pass-word-1`.
