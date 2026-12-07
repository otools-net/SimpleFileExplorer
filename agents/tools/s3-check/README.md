# S3 check with real servers

The suites never call an S3 service (`FakeS3`). Two checks with real ones:

## Automated: two servers in Docker (`run.sh`)

```sh
bash agents/tools/s3-check/run.sh          # Git Bash; Docker Desktop started first
bash agents/tools/s3-check/run.sh --keep   # leaves the servers up (then: docker compose -f … down -v)
COMPOSE_PROJECT_NAME=sfe-s3-check-x bash agents/tools/s3-check/run.sh   # another project name (parallel agents)
```

- Starts **Garage** (`dxflrs/garage:v2.6.0`, region `garage`, one node, its layout, bucket `sfe-check` and a key of
  known id and secret made with its CLI) and **RustFS** (`rustfs/rustfs:1.0.7`, a server like MinIO, region
  `us-east-1`, the bucket made by the tests), behind **nginx** serving https on `https://localhost:8451` (Garage) and
  `https://localhost:8452` (RustFS). Data in 96 MB tmpfs mounts, memory capped; a self-signed certificate made once
  with openssl in `%TEMP%/sfe-s3-certs`.
- **MinIO's image is no longer published** (`minio/minio` is gone from Docker Hub, `quay.io/minio/minio` asks for a
  sign-in, 2026-12): RustFS stands in for it. MinIO, Garage and RustFS are AGPL: they only run in Docker here, as
  servers; no code of theirs was read.
- Runs `S3LiveTests` (Sfe.Tests, category `LiveS3`) against each through `run.mjs`, then removes the containers.
  Six tests, files of a few bytes to 11 MB (parts of 5 MB, S3's smallest, so the multipart upload and the copy in
  ranges are real), each test in a folder of its own removed after; about a minute per server. The tests are
  inconclusive without `SFE_TEST_S3_ADDRESS`; they trust only the certificate named by `SFE_TEST_S3_CERT` and skip
  the private-address check (their own transport).
- Against another service (a bucket of yours): `SFE_TEST_S3_ADDRESS`, `SFE_TEST_S3_REGION`, `SFE_TEST_S3_BUCKET`,
  `SFE_TEST_S3_ACCESS_KEY`, `SFE_TEST_S3_SECRET_KEY` (and `SFE_TEST_S3_CREATE_BUCKET=1` to make the bucket first),
  then `run.mjs dotnet -- -p:SfeSkipWebClient=true --filter FullyQualifiedName~S3LiveTests`. It writes and deletes a
  `sfe-live-…` folder there.
- `MSYS_NO_PATHCONV=1` (needed for `garage`'s own path in the container) also leaves `/c/…` paths unconverted: the
  compose file and certificate folder are given to Docker as Windows paths (`cygpath -m`). Garage's log lines carry
  colour codes: filter them with `grep -v INFO`, not `" INFO "`.
- `COMPOSE_BAKE=false`: compose's bake build asks for file-system grants on Windows and stops.
- Afterwards, free the machine: `docker image rm dxflrs/garage:v2.6.0 rustfs/rustfs:1.0.7 nginx:1.29-alpine`.
- What it found the first time (2026-12-07): Garage answers a wrong secret with `403 AccessDenied`, not
  `SignatureDoesNotMatch`, so the sign-in's message names both the key and its rights. Both servers took
  `UNSIGNED-PAYLOAD`, `encoding-type=url`, `UploadPartCopy` and `DeleteObjects` with `Content-MD5`.

## By hand, before a release

Someone runs this list on a scratch install ([running-the-app](../../docs/environment/running-the-app.md)) against
at least one hosted service (Amazon S3, Backblaze B2 or Wasabi), and notes the date, the service and SFE version in
the release's notes. What SFE does with S3: [s3-connections](../../docs/features/s3-connections.md).

### Sign-in

- [ ] My account › Connections › Add, S3-compatible storage: the address, region, bucket, access key ID and secret;
  **Continue** connects at once, the row shows `bucket on host`.
- [ ] A wrong secret, a bucket that isn't there, a wrong region (the message names the bucket's region on AWS), an
  `http://` address (refused before any call), a key without the right to list.
- [ ] A private address without `AllowPrivateAddresses`: "on this computer or its network"; with it: connects.
- [ ] The server's log: no secret, no `Authorization` header in any line.

### Browse, read and write

- [ ] Names with spaces, `#`, `%`, `+`, `?`, accents and emoji list, open and download.
- [ ] A folder of 5,000 files lists (5 pages of 1,000), sorted.
- [ ] A video seeks (ranges); a photo and a PDF open; thumbnails come from SFE's cache.
- [ ] New folder (its marker appears in the service's console as `name/`), rename a file and a folder, move, copy,
  delete; a folder emptied stays.
- [ ] A folder of more than 1,000 files: rename refused with the message, nothing changed.
- [ ] Upload a 2 GB file: nothing reaches the service until the last part, then parts of 16 MB; the service lists no
  unfinished multipart upload afterwards.
- [ ] Index the connection (Run now): every sync lists every folder; search finds its files.
