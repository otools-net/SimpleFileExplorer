# Proxy check: what SFE sees behind a reverse proxy

What SFE takes for the visitor's address, scheme and host behind the usual reverse proxies, checked live in Docker
(step 0.1 of the 2026-12 audit's plan, done; finding B1 of
[security-audit-2026-12](../../docs/development/security-audit-2026-12.md)).
How SFE reads a proxy: [security](../../docs/development/security.md), `LocalVisitor`, `UseForwardedHeaders`.

```sh
bash agents/tools/proxy-check/run.sh            # Git Bash; Docker Desktop started first
bash agents/tools/proxy-check/run.sh --build    # rebuilds the SFE image from this checkout first
bash agents/tools/proxy-check/run.sh --keep     # leaves it up (then: docker compose -p sfe-proxy-check down -v)
```

- SFE is the Docker image built from this checkout (`sfe:proxy-check`, built when missing: about 10 minutes the
  first time; `SFE_CHECK_IMAGE=sfe:wt-x` uses another tag, as in the security check), in **Local** mode, listening on `localhost:8080` only, set up with a fixed code and the account
  `owner`.
- Each proxy runs in a container sharing SFE's network (`network_mode: service:sfe`): it reaches SFE on localhost, as
  a proxy on the same computer does. TLS on each with a self-signed certificate for `sfe.test`
  (`%TEMP%/sfe-proxy-certs`, made once with openssl; Caddy and Traefik use their own).
  - 8001 nginx, a bare `proxy_pass`; 8002 nginx with `Host`, `X-Forwarded-For`, `X-Forwarded-Proto` set.
  - 8003 Caddy (`reverse_proxy`, `tls internal`); 8004 Traefik (file provider, its default certificate).
  - 8005 Apache `ProxyPass`; 8006 the same with `ProxyPreserveHost On`; 8007 the documented block (also
    `RequestHeader set X-Forwarded-Proto "https"`).
  - nginx 8002, Caddy, Traefik and Apache 8007 are the blocks of
    [docs/administration/internet.md](../../../docs/administration/internet.md): change both together.
  - IIS (ARR) can't run here: not checked.
- Two visitors, `visitor-a` (172.31.250.10) and `visitor-b` (.11), call `https://sfe.test:<port>`. Per proxy the
  script reads:
  - **Local gate:** anonymous `GET api/v1/browse`: 401 = Local mode's gate let the visitor through, 403 = refused;
    once as curl sends it (no `Origin` / `Referer`), once as a browser on the app's page (`Referer` of the public
    name, `Sec-Fetch-Site: same-origin`), which `LocalVisitor` refuses since plan step 1.1.
  - **Cookie Secure:** the sign-in's `Set-Cookie` (= SFE saw https).
  - **onThisComputer:** `GET api/v1/installation` signed in (what `LocalVisitor.IsOnThisComputer` answered).
  - **One sign-in limit for two visitors:** five wrong passwords from a for a name, then one from b: "Too many"
    means b is blocked by a's failures.
  - **Host SFE is given** (the "Request starting" log line, before `UseForwardedHeaders`) and **address seen** (the
    "Sign-in refused … from" line).
- **fail2ban:** the docs' filter (`fail2ban/filter.d/sfe.conf`) run by `fail2ban-regex` (image
  `crazymax/fail2ban`) on the log file SFE wrote (`Sfe:Logs:WriteFiles` on): it should match every "wrong name or
  password" line.
- The sign-in rate limit is raised (`SignInsPerMinute` 1000) so that the bare cases, all from 127.0.0.1, don't run
  into it; the throttle is keyed the same way.
- Light: SFE under 768 MB, the proxies a few MB each; the run itself takes about a minute once the image exists.
- Afterwards, free the machine: `docker image rm sfe:proxy-check nginx:1.27-alpine caddy:2.8-alpine traefik:v3.1
  httpd:2.4-alpine curlimages/curl:8.10.1 crazymax/fail2ban:1.1.0`, `docker desktop stop`, `wsl --shutdown`.
- Results: under B1 in the audit note.
