# S3-compatible connections

Code: `src/Sfe.Core/Connections/S3/` (`S3Provider`, `S3SignIn`, `S3Credentials`, `S3Signer`, `S3Api`, `S3Errors`,
`S3Listings`, `S3Objects`, `S3Multipart`, `S3Copies`, `S3Places`, `S3Trees`, `S3Writes`, `S3Uploads`, `S3Storage`,
`S3Limits`). Tests: `S3StorageTests` (the contract of `FakeStorageTests`), `S3ProviderTests` (sign-in, signature,
addressing, errors), `S3LargeWriteTests` (parts, ranges, bounds), `S3StoreTests` (Sfe.Client.Tests,
`FileStoreContract`), `S3LiveTests` (real servers); fake `tests/Sfe.Tests/Infrastructure/Connections/FakeS3.cs`
(+ `.Writes.cs`), `LiveS3Server`. Check tool: [agents/tools/s3-check](../../tools/s3-check/README.md). The provider
contract: [connection-providers](connection-providers.md). User docs:
[S3-compatible storage](../../../docs/administration/connections.md#s3-compatible-storage).

**State (F6.1, 2026-12-07): done.** Sign-in, browsing, ranged reads, uploads (in parts from 64 MB), new folders,
renames, moves, copies (in ranges over 5 GB), deletes. No thumbnails, change cursor, hash, trash or space. Tried
live with Garage and RustFS; AWS, B2 and Wasabi not yet (owner's list in the check tool's README).

## No SDK (decided 2026-12-07)

- SFE signs requests itself (AWS Signature Version 4, `S3Signer`, built from AWS's documentation; the documented
  "GET Object" example is a test) over the `HttpClient` of `OutboundPolicy`, as WebDAV does without a package.
- Not `AWSSDK.S3` (Apache-2.0): it brings `AWSSDK.Core` and its own HTTP pipeline (retries, redirects, endpoint and
  region resolution) that would have to be bent through `OutboundPolicy`'s guard, and its recent versions add
  checksums by default that several S3-compatible services refuse. SFE needs eleven calls (`ListObjectsV2`, `HEAD`,
  `GET`, `PUT`, `CopyObject`, `DELETE`, `DeleteObjects`, the four multipart ones): a few hundred lines it controls.
- Payloads: empty ones signed by their hash, XML bodies by theirs, files and parts as `UNSIGNED-PAYLOAD` (allowed
  over https, which is all SFE calls). Signed headers: `host`, `range`, every `x-amz-*`.

## Sign-in and credentials

- Kind `s3`, no `ProviderApp`. One method, `Password`, fields `address` (`Address`), `region`, `bucket`, `accessKey`,
  `secretKey` (`Secret`); every field is required by the wizard (it asks every field filled), so `region` has no
  default: the label says `us-east-1` when the service names none.
- Checked before any call (`S3SignIn.CredentialsOf`): https, a host and nothing else (no path, user info, query);
  region `[A-Za-z0-9_-]{1,64}`; bucket `[A-Za-z0-9._-]{1,255}` (services refuse their own stricter rules). Then one
  `ListObjectsV2` of one key: key refused, no bucket, another region (`AuthorizationHeaderMalformed`, a 301 or 307,
  naming `x-amz-bucket-region` when told), any other refusal (Garage answers a wrong secret `AccessDenied`) are each
  a `Refused` saying what to change.
- Kept (protected like every connection's): JSON `{ endpoint, region, bucket, accessKey, secretKey }`; unreadable →
  `CredentialsEnded`. Account shown `bucket on host`, account id `host/bucket` (the access key id is not shown).
- Errors name the status and S3's code only (`S3Errors`): never the key, the bucket, the access key, nor what a
  `SignatureDoesNotMatch` body tells (it holds the string signed).

## Addresses and outbound rule

- `S3Provider.RuleOf` = WebDAV's: any host, the address checked when connecting (`AllowPrivateAddresses`),
  `AllowedHosts`. A MinIO at home needs that setting **and** a certificate the server trusts.
- Bucket in the host (`bucket.s3.region.amazonaws.com`) only on `*.amazonaws.com` and for a name without dots
  (a certificate's `*.host` covers one level); in the path (`host/bucket/key`) everywhere else, which every
  S3-compatible service takes. No redirect is followed: a bucket of another region is a `Refused`.
- Keys escaped part by part (`Uri.EscapeDataString`, `/` kept); the canonical path is the request's `AbsolutePath`,
  the query built already sorted. Listings ask `encoding-type=url` and decode only when the answer says so
  (`WebUtility.UrlDecode`: AWS writes spaces as `+`).

## Folders are prefixes

- A folder is the start of its objects' keys; an empty one is a marker, an empty object `path/` (the console's and
  rclone's way). `GetAsync`: `HEAD` of the key, else a listing of one key under `path/`. Both a file `a` and a folder
  `a/` can exist: the listing shows both (`UniqueNames` stays true; rare).
- `ListAsync`: `ListObjectsV2` with `delimiter=/`, 1,000 keys a page, the service's continuation token as the cursor
  (keyed by the last key: items deleted between pages move nothing). A first page with nothing under the prefix is
  `NotFound` (so a file's path is no folder). Keys SFE can't address (`//`, `.`, `..`, characters `RemotePaths`
  refuses) are left out; the marker itself is not an item.
- New items need their folder there (`CheckFolderAsync`): S3 would take any key, but a folder would appear from
  nowhere. A folder emptied by a delete or a move gets a marker (`KeepFolderAsync`), the bucket's top never.

## Writes

- Names placed before writing (`S3Places.PlaceAsync`): taken → `Exists`; `KeepBoth` lists only the keys starting
  with the name's stem and ` (` (at most 5 pages), not the folder; `Replace` only a file over a file. Case counts
  (`CaseInsensitiveNames` false).
- A file moved or renamed: `CopyObject`, then `DELETE` (S3 can't rename); over `S3Limits.CopyMultipartFrom` (5 GB, S3's
  `CopyObject` limit) copied in ranges of 512 MB (`UploadPartCopy`), aborted on a failure. A 200 answer may carry an
  `<Error>` body (copy, completion): read as the error.
- A folder: its objects listed whole first, at most `TreeItems` (1,000) for a move, rename or copy and `DeleteItems`
  (10,000) for a delete, else `Refused` before anything changes (renames run inside the request that asked). Copied
  8 at once, the copies deleted again when one fails; a move then deletes the sources by `DeleteObjects` (1,000 a
  request, `Content-MD5` as AWS asks); a failure there says the folder is in both places.
- `DELETE` answers 204 for a missing key: the item is looked up first (`NotFound`). Deletes are for good
  (`OwnTrash` false); a versioned bucket keeps the old versions out of SFE's sight.

## Uploads

- Parts wait in `SpooledUploads` as for WebDAV (S3 parts are 5 MB at least but the last, and the key is only known
  at the finish), so an upload goes on after a restart. `Finish`: whole (else `Refused`), folder there, name placed,
  then one `PUT` under `MultipartFrom` (64 MB), else a multipart upload in parts of `max(16 MB, length / 10,000)`,
  each part tried twice, the upload aborted on a failure. The spool file goes only once the object is made, so a
  failed finish can be finished again. Over 5 TB: `TooLarge` at the begin.
- The uploader's date is not kept: S3 dates an object by its writing.

## Traps

- `minio/minio` is no longer on Docker Hub (2026-12): the check runs Garage and RustFS.
- The client's add-connection wizard asks every field of a method filled (`signInReady`): an optional field
  (FTP's `certificate`, its `plain` box) blocks its **Next**; S3 has none.
- The fake checks the access key and region of `Authorization`, not the signature: the signature is checked by
  `S3ProviderTests.TheSignatureIsAwssDocumentedExample` (AWS's example) and by the live tests.
