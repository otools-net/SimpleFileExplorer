# Docker compose examples

Each folder below holds a `docker-compose.yml` for one way of running SFE in Docker. Choose the folder that is
closest to what you need, copy it to your server, and change the values that its comments point at.

| Folder | What it sets up |
|---|---|
| [`docker-compose.yml`](../docker-compose.yml) at the top of the repository | SFE alone on port 8080, with the built-in SQLite database. Its comments show the optional settings. Start here if you are not sure. |
| [postgres](postgres/docker-compose.yml) | SFE with PostgreSQL as its database. |
| [caddy](caddy/docker-compose.yml) | SFE on the internet over https, behind Caddy. Caddy gets the certificate by itself. |
| [traefik](traefik/docker-compose.yml) | SFE on the internet over https, behind Traefik. Traefik gets the certificate by itself. |
| [host-proxy](host-proxy/docker-compose.yml) | SFE behind a reverse proxy that is installed on the server itself (nginx, Apache…). |
| [several-libraries](several-libraries/docker-compose.yml) | Several libraries, one space each, with the database, the caches and the logs on volumes of their own. |
| [mail](mail/docker-compose.yml) | SFE that sends e-mail through your SMTP server, so that people can reset a forgotten password. |

## Using an example

1. Copy the folder to your server. The `caddy` folder also needs its `Caddyfile`.
2. Open `docker-compose.yml` and read the comments at its top. They say which values you must replace, such as
   `files.example.com` or a password.
3. Replace `/srv/media` with the folder of your library. If SFE should only browse the library, add `:ro` at the end
   of that line.
4. In the folder, run `docker compose up -d`.
5. Run `docker compose logs sfe` and copy the setup code that SFE prints.
6. Open SFE in your browser, enter the setup code, and create the administrator.

To update SFE later, run `docker compose pull` and then `docker compose up -d` in the same folder.

## Combining examples

You can combine the examples. Copy the lines under `environment:` and `volumes:` from one file into the other. For
example, to use PostgreSQL behind Caddy, add the `db` service, the two database lines under `environment:` and the
`depends_on:` lines of the `postgres` example to the `caddy` example.

## More

- [Docker](../docs/docker.md) explains the image, its folders and its settings.
- [Putting SFE on the internet](../docs/administration/internet.md) has the whole checklist for a server that other
  people reach from the internet, and the block to give to each reverse proxy.
- [Configuration](../docs/configuration.md) lists every setting. In a compose file, write `__` where the setting's
  name has `:`. For example, `Sfe:Mail:Host` becomes `Sfe__Mail__Host`.
