# FTP check with real servers

The suites never call an FTP server (`FakeFtp`, `FakeFileServer`). Two checks with real ones:

## Automated: two servers in Docker (`run.sh`)

```sh
bash agents/tools/ftp-check/run.sh          # Git Bash; Docker Desktop started first
bash agents/tools/ftp-check/run.sh --keep   # leaves the servers up (then: docker compose -f … down -v)
```

- Makes once (in `%TEMP%/sfe-ftp-keys`) a self-signed certificate for `localhost` with openssl, and SFTPGo's
  `users.json`.
- Starts **SFTPGo** (`drakkan/sftpgo:v2.7.6-alpine-slim`) on `localhost:2121` (explicit TLS required), `2990`
  (implicit TLS, `ftps://`) and `2123` (TLS optional: the plain FTP run), passive ports 50000–50019; and **vsftpd**
  (`delfer/alpine-ftp-server`, no `MLST`) on `localhost:2122` with TLS required, passive ports 21000–21009. Both sign
  in `ann` (`pass word 1` on SFTPGo, `pass-word-1` on vsftpd: its `USERS` can't hold a space). 64–128 MB of memory
  each, nothing kept after `down`.
- Runs `FtpLiveTests` (Sfe.Tests, category `LiveFtp`) against each of the four through `run.mjs`, then removes the
  containers. Seven tests: the certificate read from the first refusal and typed back, 8 ranged reads at once over
  the session pool, the container restarted under a kept session (`SFE_TEST_FTP_CONTAINER`, explicit runs only),
  names of every kind, a 3 MB upload in parts with its date, moves and clashes, deletes. About 2 minutes per run.
  Inconclusive without `SFE_TEST_FTP_ADDRESS`, so **never in CI**; they allow private addresses.
- Against another server (a NAS): `SFE_TEST_FTP_ADDRESS` (`nas:21/folder`, `ftps://nas/folder`),
  `SFE_TEST_FTP_NAME`, `SFE_TEST_FTP_PASSWORD`, `SFE_TEST_FTP_PLAIN=1` for plain FTP, then
  `node agents/tools/tests/run.mjs dotnet -- --filter FullyQualifiedName~Tests.FtpLiveTests` (`~FtpLiveTests` alone
  also picks `SftpLiveTests`). It writes and deletes a `sfe-live-…` folder there.
- Afterwards, free the machine: `docker image rm drakkan/sftpgo:v2.7.6-alpine-slim delfer/alpine-ftp-server`,
  `docker desktop stop`, `wsl --shutdown`.
- What it found the first time (2026-11-29): FluentFTP refused names with `%` as URL encoding (now off).

## By hand, before a release

On a scratch install ([running-the-app](../../docs/environment/running-the-app.md)) against at least a NAS's FTP
server and one on Linux or Windows (FileZilla Server); note the date, the servers and SFE version in the release's
notes.

- [ ] My account › Connections › Add, FTP: the server, user name and password. With the NAS's own certificate, the
  first **Continue** shows its fingerprint; it matches the NAS's (or `openssl x509 -noout -fingerprint -sha256`);
  copied into **Server's certificate**, **Continue** connects. A server with a certificate from an authority
  connects at once.
- [ ] A server without TLS is refused naming **Plain FTP**; ticked, it connects.
- [ ] `ftps://` on port 990 connects.
- [ ] Replace the server's certificate with another self-signed one: the next listing asks to sign in again.
- [ ] Folders and files with spaces, `#`, `%`, accents and emoji list and open; a link to a folder lists; deleting
  the link keeps what it points at.
- [ ] A video seeks; a photo and a PDF open; a zip of a folder downloads.
- [ ] New folder, rename, move by cut and paste; delete (the dialog says it can't be undone); a copy inside runs as
  a transfer.
- [ ] Upload a 2 GB file: `name.….sfe-partial` grows on the server, then takes its name with the file's date.
- [ ] A server behind a router reached from outside: listings and downloads work (passive ports forwarded).
- [ ] The server's log: no password in any line of SFE's log.
