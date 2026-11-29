# SFTP check with real servers

The suites never call an SFTP server (`FakeSftp`, `FakeFileServer`). Two checks with real ones:

## Automated: two servers in Docker (`run.sh`)

```sh
bash agents/tools/sftp-check/run.sh          # Git Bash; Docker Desktop started first
bash agents/tools/sftp-check/run.sh --keep   # leaves the servers up (then: docker compose -f … down -v)
```

- Starts **OpenSSH** (`atmoz/sftp:alpine`) on `localhost:2231` (the account's writable folder is `/files`: its home
  is a chroot owned by root) and **SFTPGo** (`drakkan/sftpgo:v2.7.6-alpine-slim`) on `localhost:2232`, both signing
  in `ann` / `pass word 1` or with an ed25519 key (passphrase `phrase 1`) made once with `ssh-keygen` in
  `%TEMP%/sfe-sftp-keys`, with SFTPGo's `users.json`; 64–128 MB of memory each, nothing kept after `down`.
- Runs `SftpLiveTests` (Sfe.Tests, category `LiveSftp`) against each through `run.mjs`, then removes the containers.
  Eight tests (with 8 reads at once over the session pool, and the container restarted under a kept session:
  `SFE_TEST_SFTP_CONTAINER`), files of a few kB and one of 3 MB in parts, each in a folder of its own removed after;
  about 2 minutes per server. The tests are inconclusive without `SFE_TEST_SFTP_ADDRESS`, so **never in CI**; they allow private
  addresses (the servers are on this computer).
- Against another server (a NAS): `SFE_TEST_SFTP_ADDRESS` (`nas:22/folder`), `SFE_TEST_SFTP_NAME`,
  `SFE_TEST_SFTP_PASSWORD`, optionally `SFE_TEST_SFTP_KEY` (a private key file) and `SFE_TEST_SFTP_PASSPHRASE`, then
  `node agents/tools/tests/run.mjs dotnet -- --filter FullyQualifiedName~SftpLiveTests`. It writes and deletes a
  `sfe-live-…` folder there.
- Afterwards, free the machine: `docker image rm atmoz/sftp:alpine drakkan/sftpgo:v2.7.6-alpine-slim`,
  `docker desktop stop`, `wsl --shutdown`.
- What it found the first time (2026-11-29): `localhost` resolves to `::1` first while Docker listened on 127.0.0.1
  only (SFE now tries each address); rclone's `serve sftp` can't take a file in several parts (left out, see
  [sftp](../../docs/features/sftp.md#real-servers-sftplivetests)).

## By hand, before a release

Someone runs this list on a scratch install ([running-the-app](../../docs/environment/running-the-app.md)) against
at least two servers (a NAS's, and OpenSSH on Linux or Windows), and notes the date, the servers and SFE version in
the release's notes.

- [ ] My account › Connections › Add, SFTP: the server, user name and password; the first **Continue** shows the
  server's key; it matches `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub` on the server; copied into
  **Server's key**, **Continue** connects; the row shows `user on host`.
- [ ] **Name and key**: a key pasted whole (OpenSSH and an RSA PEM one), with and without a passphrase.
- [ ] A wrong password, a folder that isn't there, a file's address, a private address without
  `AllowPrivateAddresses`: each says what is wrong.
- [ ] Change the server's host key (regenerate it): the next listing asks to sign in again; the form shows the new key.
- [ ] Folders and files with spaces, `#`, `%`, accents and emoji list and open; a link to a folder lists; deleting the
  link keeps what it points at.
- [ ] A video seeks; a photo and a PDF open; a zip of a folder downloads.
- [ ] New folder, rename, move by cut and paste; delete (the dialog says it can't be undone); a copy inside is refused.
- [ ] Upload a 2 GB file: `name.….sfe-partial` grows on the server, then takes its name with the file's date.
- [ ] Copy and move between the library and the connection; index the connection (every folder listed each sync).
- [ ] The server's log: no password in any line of SFE's log.
