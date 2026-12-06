# WebDAV server: threats and answers

Status: F1.1, F1.2 and F1.3 (locks) built (2026-12-06). The design: [webdav-server](webdav-server.md). Rules it keeps:
[security](../development/security.md); the open-internet audit:
[security-audit-2026-12](../development/security-audit-2026-12.md).
WebDAV is the first place SFE takes a secret in `Authorization: Basic` and the first write protocol a program drives
on its own: the next security audit gets a section on it (F1.4).

| Threat | Answer | Test (step) |
|---|---|---|
| **Path traversal** in the URL | decoded once; segments with `/`, `\`, NUL, `.`, `..` or empty refused; `LibraryPaths.TryResolve` (trailing dots, 8.3 names, `::$DATA`, `.sfe`), `RealPath` for links, `Protected` / `ProtectedFromWrites`, server files | the path list of security.md as `/dav/<slug>/…`, double-encoded `%252e`, a junction leading out (F1.1, writes F1.2) |
| **`Destination` pointing elsewhere** | same host and port as the request, `/dav/{same slug}/`, then every check of a path; another space 502; another host 502; into itself 403 | each case, and a `Destination` with `..` or an encoded `/` (F1.2) |
| **XML attacks** (entities, DTD, external references, deep nesting, huge bodies) on PROPFIND, PROPPATCH, LOCK | `XmlReader`: `DtdProcessing.Prohibit`, no resolver, body caps (64 KB; LOCK 16 KB) read before parsing, depth ≤ 16 counted, at most 100 properties asked / 50 set, owner kept ≤ 1 KB as text | billion laughs, an external entity, 10 000 nested elements, a 10 MB body: 400 or 413, memory flat (F1.1, F1.3) |
| **Huge PROPFIND as a DoS** | depth infinity refused (403), depth 1 streamed from the disk, nothing per request from the index, `dav-listing` 4 at once per account | a folder of 20 000 entries, memory measured; ten listings at once queue (F1.1) |
| **Token guessing** | the access tokens' throttle (per address and lookup, IPv6 /64, address blocked after 4 × limit different lookups), shared code with bearers | wrong Basic passwords throttled; a right token from another address still works (F1.1) |
| **Token theft** (sniffed, kept by a device) | `webdav-without-https` warning; one token per device, revocable, rights and space limited, `LastUsed` / `LastUsedFrom` shown; never in a URL, log or answer | grep of logs and answers after wrong and right tokens (F1.1) |
| **A browser's cached Basic credentials** used by another site (CSRF) | `/dav` never acts on `POST` (405); PUT, DELETE and the WebDAV methods need a CORS pre-flight, never granted; cookies ignored on `/dav` | a cross-site form POST and a `fetch` PUT from another origin (F1.2) |
| **A library file run as the app** when opened at its `/dav` address in a browser | `ServeFile`'s protections: sandbox CSP, `nosniff`, safe types, attachment outside media; CORP `same-origin` | `.html`, `.svg`, `.js` through `/dav` (F1.1) |
| **A session cookie used on `/dav`** | the scheme selector never picks the cookie there: 401 | signed-in client without a token (F1.1) |
| **Rights or rules changed, account disabled, token revoked** while a client stays mounted | everything evaluated per request; jobs re-check per item (`JobToken`) | each case between two requests; a revoked token stops a running COPY job (F1.1, F1.2) |
| **A token for one space used on another** | the slug's space must be the token's (or reached by the account for unlimited tokens): 404 like an unknown slug | (F1.1) |
| **Space enumeration** | before sign-in every path is 401; after, unknown, off and unreachable spaces are the same 404 | (F1.1) |
| **Lock exhaustion** | 1 000 locks per account, 10 000 per space (503 and a security warning), timeouts capped (`WebDav:LockMinutes`, 60), expired locks swept at most each minute, nothing stored | caps lowered in a test; an expired lock frees its file (F1.3) |
| **Lock stealing or denial** | a lock binds WebDAV writes only (the web app still changes the file); UNLOCK and `If` tokens only from the lock's account (not even administrators unlock another's); the space's top can't be locked; LOCK needs `files.upload` | another account's token in `If`: 423; its UNLOCK: 403 and logged; a read-only account's LOCK: 403 (F1.3) |
| **Filling the disk** | `MaxFileSizeMegabytes`, free-space margin checked before and while writing (507), F5 quotas later; partials removed on abort | a PUT larger than the margin; a cut-off PUT leaves nothing (F1.2) |
| **Slow or endless bodies** | Kestrel's `MinRequestBodyDataRate`; `dav-put` 4 at once per account | (F1.2, by review) |
| **Overwrite destroying data** | replaced files and folders go to the trash or become previous versions; `Overwrite: F` honoured | (F1.2) |
| **Access widened by a folder move** | allowed (owner's choice), logged as a security warning naming who gains (`CompareMoveAsync`) | moving a private folder into a shared one: moved and logged (F1.2) |
| **Header parsing** (`If`, `Depth`, `Timeout`, `Overwrite`, `Destination`) | bounded grammars and lengths (8 KB), unknown values 400 | malformed and oversized headers (F1.1–F1.3) |
| **Information in answers** | fixed sentences, no paths outside the space, no version, no exception text; 404 for hidden and missing alike | `VersionDisclosureTests` style for `/dav` (F1.1) |
| **Local mode** | this computer only, administrators' tokens only | a token from another address on a Local server (F1.1) |

Known limits, said in the user docs: anyone holding a token (and the account's name) is that account for what the
token allows until it is revoked or expires; Basic over plain http shows the token to the network; locks are lost
at a restart.
