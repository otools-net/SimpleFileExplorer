# Security check: the internet set-up attacked from outside

SFE put online as [docs/administration/internet.md](../../../docs/administration/internet.md) says, then attacked by a
container standing for the internet (step 7.1 of the 2026-12 audit's plan, done). One line per check, PASS or FAIL;
the exit code is 1 when one failed.

```sh
bash agents/tools/security-check/run.sh            # Git Bash; Docker Desktop started first
bash agents/tools/security-check/run.sh --build    # rebuilds the SFE image from this checkout first (~10 min)
bash agents/tools/security-check/run.sh --keep     # leaves it up (then: docker compose -p sfe-security-check down -v)
```

- SFE is the image of the [proxy check](../proxy-check/README.md) (`sfe:proxy-check`, built from this checkout when
  missing; `SFE_CHECK_IMAGE=sfe:wt-x` uses another tag, so that a worktree's `--build` leaves the shared one alone),
  External mode, listening on `localhost:8080` only, `AllowedHosts` `sfe.test;localhost`, `RequireHttps`, no guests,
  the metrics page on without a token; set up with a fixed code and the account `owner`.
- nginx shares SFE's network (a proxy on the same computer) with the documented block on 443 and a redirect on 80,
  TLS by the proxy check's self-signed certificate for `sfe.test`.
- The attacker (172.31.251.66) tries, through the proxy:
  - **anonymous** routes that need a session (401), the setup again, the installation page without the code, what
    the update page tells a stranger (no version, hosting `other`);
  - **health and metrics** (F8): `/health/ready` and `/health/live` answer one word; `/metrics` through the proxy
    on SFE's computer, and with a made-up token, answers 404, while `localhost:8080` from that computer reads it;
    the container's own health check is `healthy`;
  - **transport**: plain http redirected, the headers of a page and of an error (HSTS, CSP, nosniff, frame, referrer,
    COOP, CORP, Permissions-Policy), a foreign `Host` refused;
  - **sign-in**: the cookie's flags (Secure, HttpOnly, SameSite), a cross-site POST without `X-SFE-Request`, a CORS
    preflight from another site, a flood of wrong passwords (waits), the same with a spoofed `X-Forwarded-For`
    (changes nothing), and the owner still signing in from another address.
  - **public links** (`shares.sh`, before the sign-in flood; public links on by `Sfe__Shares__Enabled`): the owner
    makes an account `sharer` in Users, which makes a folder link without downloads and one with a password. The
    guest's pass cookie (Path of its share only, Secure, HttpOnly, SameSite=Strict); `X-Robots-Tag`,
    `private, no-store` and CORP `same-origin` on a shared answer, `X-Robots-Tag` on `/share`; a share's id without
    its pass, with another share's pass, the pass renamed for another share (404); paths out of the link (`..`,
    encoded, `\`, absolute, `::$DATA`, `.sfe`, a sub-folder not shown) on `items`, `raw`, `thumbnail` and `zip`
    (404); a download the link refuses (403); the right password after five wrong ones (429); the link while its
    owner is disabled (404), then enabled again (200); after a minute, 21 made-up links (404), then the real one
    (429: the address waits).
  - **links that receive files** (`shares.sh`, A2.1; `Album` made writable for SFE's account): the owner makes one on
    `Album` (30 bytes in all, 20 per file).
    Its summary names no file and every reading route answers 404; names that leave the folder or mean another file
    (`..`, `/`, `\`, absolute, `::$DATA`, an 8.3 short name) are refused (400), a file over 20 bytes too (413); a
    chunk past the size given (400); the upload's chunk through the reading link or the owner's own upload routes
    (404); a file sent as `a.txt` keeps the one there and both are kept; four files of 10 bytes started at once with
    25 bytes left: two start, two are refused as full (409). An empty POST goes with `--data ''` (Content-Length 0,
    as browsers send it): nginx answers 400 to a POST without any length.
  - **links to a collection** (`shares.sh`, A3.3; `Private/hidden.txt` added): the sharer's collection holds
    `Album/a.txt` and `Private/hidden.txt`; the owner's private and shared collections can't be shared by the sharer
    (404, 400). The guest's list names no folder; once a folder rule hides `Private` from Users, the hidden file
    leaves the list, and its id and the id of the owner's collection's file answer 404 on `items`, `raw`,
    `thumbnail` and `zip`; paths and malformed ids (404); ids guessed one by one answer only for `a.txt`; the zip
    (200) names no folder; the collection deleted ends the link (404).
- Light: SFE under 768 MB; a run takes about three minutes once the image exists (two waits of a minute for the
  rate limits).
- Afterwards, free the machine: `docker image rm sfe:proxy-check nginx:1.27-alpine curlimages/curl:8.10.1`,
  `docker desktop stop`, `wsl --shutdown`.
- Results and findings: the audit note's "Attacked from outside" ([security-audit-2026-12](../../docs/development/security-audit-2026-12.md)).
