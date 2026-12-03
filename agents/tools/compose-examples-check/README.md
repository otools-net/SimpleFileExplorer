# Compose examples check

Checks the compose examples of `docker/` and the repository's `docker-compose.yml`
([docker note](../../docs/environment/docker.md), user doc `docker/README.md`).

```sh
bash agents/tools/compose-examples-check/run.sh            # Git Bash; needs the docker CLI only
bash agents/tools/compose-examples-check/run.sh --live     # Docker Desktop started first
bash agents/tools/compose-examples-check/run.sh --live --build   # rebuilds the SFE image from this checkout first
```

- Without option: `docker compose config -q` on every file, and every folder of `docker/` has its line in
  `docker/README.md`. A few seconds.
- `--live` starts three examples as they are written, plus the overrides of this folder (`live.override.yml`: the
  image `sfe:proxy-check` or `SFE_IMAGE`, an empty volume as the library, a fixed setup code, no port on the host, a
  curl container as the visitor):
  - **postgres:** set up, sign in, the account's row is in PostgreSQL.
  - **caddy** (`Caddyfile.test`: the example's block with `tls internal`) and **traefik** (its default certificate;
    its ACME request for `files.example.com` fails, as expected): set up through https, the sign-in cookie is
    `Secure`, and the "Sign-in refused … from" log line names the visitor's address, not the proxy's (so
    `TrustedProxies` matches the example's network).
- host-proxy, several-libraries and mail are only validated: they differ from the checked ones by settings covered
  elsewhere (`proxy-check`, `mail-check`).
- The image is built when missing (about 10 minutes the first time). About 2 minutes once it exists.
- Afterwards, free the machine: `docker image rm sfe:proxy-check caddy:2 traefik:v3 curlimages/curl:8.10.1`,
  `docker desktop stop`, `wsl --shutdown`.
