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
  missing), External mode, listening on `localhost:8080` only, `AllowedHosts` `sfe.test;localhost`, `RequireHttps`,
  no guests; set up with a fixed code and the account `owner`.
- nginx shares SFE's network (a proxy on the same computer) with the documented block on 443 and a redirect on 80,
  TLS by the proxy check's self-signed certificate for `sfe.test`.
- The attacker (172.31.251.66) tries, through the proxy:
  - **anonymous** routes that need a session (401), the setup again, the installation page without the code, what
    the update page tells a stranger (no version, hosting `other`);
  - **transport**: plain http redirected, the headers of a page and of an error (HSTS, CSP, nosniff, frame, referrer,
    COOP, CORP, Permissions-Policy), a foreign `Host` refused;
  - **sign-in**: the cookie's flags (Secure, HttpOnly, SameSite), a cross-site POST without `X-SFE-Request`, a CORS
    preflight from another site, a flood of wrong passwords (waits), the same with a spoofed `X-Forwarded-For`
    (changes nothing), and the owner still signing in from another address.
- Light: SFE under 768 MB; a run takes about a minute once the image exists.
- Afterwards, free the machine: `docker image rm sfe:proxy-check nginx:1.27-alpine curlimages/curl:8.10.1`,
  `docker desktop stop`, `wsl --shutdown`.
- Results and findings: the audit note's "Attacked from outside" ([security-audit-2026-12](../../docs/development/security-audit-2026-12.md)).
