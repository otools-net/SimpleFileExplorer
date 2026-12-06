# Putting SFE on the internet

SFE's defaults fit a home network: plain http, any host name, a single owner. A server that strangers can reach needs
a few more things: https in front, the visitors' real addresses, and the doors that are fine at home closed. This page
gathers them. Once done, the [exposure check](README.md#exposure-check) on the administration overview should say
**Nothing found**.

## Checklist

- **A reverse proxy with https** in front of SFE, passing the forwarding headers ([below](#the-reverse-proxy)), and
  SFE's own port not reachable from outside ([the firewall](#the-firewall)).
- **Use https only** (`Sfe:Security:RequireHttps` = `true`, or [Installation](system.md#installation)), then restart
  SFE: the sign-in cookie never travels over plain http, and browsers keep to https.
- **The host names people use**, and only those: `AllowedHosts`, e.g. `"AllowedHosts": "files.example.com;localhost"`.
- **External mode set in the configuration** (`Sfe:Mode` = `External`; the Docker image sets it), so that the setup
  always asks for the setup code.
- **No guests** unless a space is meant to be public: `Sfe:Security:AnonymousGuests` = `false`; otherwise check the
  Guests group's rights and the [folder access](spaces-and-accounts.md#folder-access) of that space.
- **Links read-only**: `Sfe:Security:LinksOutsideLibrary` = `ReadOnly`, so a link in a library can't be used to change
  files elsewhere on the server.
- **A second step at sign-in** for administrators: each turns one on (My account › Second step at sign-in), and
  `Sfe:Security:RequireSecondStep` = `Administrators` (or `Everyone`) makes it a rule.
- **Long passwords**: `Sfe:Security:MinimumPasswordLength` = 12 or more (administrators already need 12:
  `AdministratorMinimumPasswordLength`; the most used passwords are always refused), long and unique passwords for
  administrators, and an account without administration rights for everyday use.
- **Connections** left to administrators, `Sfe:Connections:AllowPrivateAddresses` off, the servers people may type
  named in `Sfe:Connections:AllowedHosts`, `Sfe:Connections:Enabled` = `false` when nobody uses them
  ([Connections](connections.md)).
- **Access tokens** off when unused (`Sfe:Security:AccessTokens:Enabled` = `false`), otherwise short lives and few
  rights ([Access tokens](spaces-and-accounts.md#access-tokens)).
- **The network drive** only in the spaces that need it (it is off by default), never without https, and a proxy
  that passes its requests ([below](#the-network-drive-webdav); [Network drive](../user-guide/network-drive.md)).
- **Public links** only in the spaces that need them (`shares.enabled`, off by default), never without https. Give
  the right to share only to the groups that need it, and consider a longest life and a password for every link
  ([Public link settings](spaces-and-accounts.md#public-link-settings)).
- **An account of its own** for SFE: the Docker image, or systemd with its hardening lines
  ([Installation](../installation.md#linux-systemd)); never the Windows service as Local System on a server for
  others. Its data folder readable by that account only.
- **Updates**: SFE and ffmpeg kept up to date; the setup code file (`data/setup-code.txt`) kept private.
- **Watching**: the "Sign-in refused" lines of the [log](logs.md) ([fail2ban](#refused-sign-ins-and-fail2ban) can
  act on them), and backups of the data folder (the keys in `data/keys` are not in the backup zip).

All the settings are described in [Configuration](../configuration.md); in Docker they are environment variables
(`Sfe__Security__RequireHttps=true`: [Docker](../docker.md#settings)).

## The reverse proxy

SFE itself speaks plain http. The proxy receives the visitors' https and passes their requests on to SFE. It must
tell SFE who each visitor is, with three headers:

- `X-Forwarded-For`: the visitor's address. Without it every visitor looks like the proxy: they share one limit of
  wrong passwords (a stranger's attempts block your own sign-in), and the log can't tell them apart.
- `X-Forwarded-Proto`: `https`. Without it SFE believes the visit is plain http: the cookie isn't marked secure.
- `Host`: the name the visitor typed (most proxies keep it; nginx and Apache don't unless told).

A proxy **on the same computer** as SFE is believed as it is. A proxy **anywhere else** (another computer, another
container, the Docker host seen from inside a container) is believed only once it is named in
`Sfe:Security:TrustedProxies` (its address, or its network like `172.16.0.0/12`); otherwise SFE ignores its headers.
A proxy on the same computer that sends no headers at all is the worst case: every visitor counts as the server's own
computer. SFE then refuses them what only that computer may do, and the exposure check says so.

Two more needs: uploads come in pieces of 8 MB (allow requests of at least 16 MB), and open listings keep one long
request open to hear of changes (`/api/v1/files/changes`, a ping every 25 seconds): the proxy must pass it on as it
comes, not buffered, and not close it before a minute.

The blocks below are checked against the Docker image by SFE's own tests of the proxies (each on the same computer
as SFE, which listens on `localhost:8080`). Replace `files.example.com`, the certificate paths and the port with
yours.

### nginx

```nginx
server {
    listen 443 ssl;
    server_name files.example.com;
    ssl_certificate /etc/letsencrypt/live/files.example.com/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/files.example.com/privkey.pem;
    client_max_body_size 16m;
    location / {
        proxy_pass http://localhost:8080;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_read_timeout 120s;
    }
}
```

The three `proxy_set_header` lines are the ones that matter: a bare `proxy_pass` sends none of them. SFE tells nginx
itself not to buffer the change feed.

### Caddy

```caddy
files.example.com {
    reverse_proxy localhost:8080
}
```

Caddy gets its certificate and sends the headers by itself.

### Traefik

With the file provider (`dynamic.yml`); Docker labels say the same:

```yaml
http:
  routers:
    sfe:
      rule: "Host(`files.example.com`)"
      entryPoints: [websecure]
      service: sfe
      tls:
        certResolver: letsencrypt
  services:
    sfe:
      loadBalancer:
        servers:
          - url: "http://localhost:8080"
```

Traefik sends the headers by itself. In another container than SFE, name its network in `TrustedProxies`.

### Apache

```apache
<VirtualHost *:443>
    ServerName files.example.com
    SSLEngine on
    SSLCertificateFile /etc/letsencrypt/live/files.example.com/fullchain.pem
    SSLCertificateKeyFile /etc/letsencrypt/live/files.example.com/privkey.pem
    ProxyPreserveHost On
    RequestHeader set X-Forwarded-Proto "https"
    ProxyPass / http://localhost:8080/ timeout=120 flushpackets=on
    ProxyPassReverse / http://localhost:8080/
</VirtualHost>
```

With `mod_proxy`, `mod_proxy_http`, `mod_headers` and `mod_ssl` enabled. Apache sends `X-Forwarded-For` by itself but
**never the scheme**: without the `RequestHeader` line SFE sees plain http. `flushpackets=on` passes the change feed on
as it comes.

### IIS

Not checked by SFE's tests. With URL Rewrite and Application Request Routing (proxy enabled in ARR's server
settings): a rewrite rule to `http://localhost:8080/{R:1}`, the host kept (`preserveHostHeader`, in
`system.webServer/proxy`), and the server variable `HTTP_X_FORWARDED_PROTO` set to `https` in the rule (allowed first
under **View Server Variables**). ARR adds `X-Forwarded-For` by itself. Response buffering off
(`responseBufferLimit="0"`) for the change feed.

### In Docker

The proxy on the Docker host reaches SFE through the port the container publishes. Publish it on the host's loopback
only, so that the plain-http port isn't on the internet beside the proxy (Docker's published ports pass by the host's
firewall):

```yaml
    ports:
      - "127.0.0.1:8080:8080"
    environment:
      Sfe__Security__TrustedProxies__0: 172.16.0.0/12
```

Seen from inside the container, the host is on Docker's network, not on the same computer: that network goes in
`TrustedProxies`. The same holds for a proxy in another container (Caddy or Traefik in the same compose file): name
the compose network, and publish no port of SFE at all. [Docker](../docker.md) has the whole compose file.

### The network drive (WebDAV)

When the [network drive](../user-guide/network-drive.md) is on in a space, the proxy has more to pass on. The apps
use the address `/dav/`, and they need four things from the proxy:

- **Every method.** Besides GET and PUT, the apps send PROPFIND, PROPPATCH, MKCOL, COPY, MOVE, LOCK, UNLOCK, DELETE
  and OPTIONS. nginx, Caddy, Traefik and Apache's `ProxyPass` pass them on as they are. IIS has a WebDAV module of its
  own, which answers these methods itself: remove the WebDAV module and its handler from the site.
- **The `Host` header as the visitor sent it, with the port.** A move, a rename, and a save of a locked file name the
  file by its whole address, which includes the host name. SFE compares that name with `Host`. If the proxy changes
  `Host`, moves and renames fail (502 Bad Gateway), and saves of locked files fail (412). The blocks above keep
  `Host`. In nginx, `$host` leaves out the port: if people reach SFE on another port than 443, write
  `proxy_set_header Host $http_host;` instead.
- **No limit on the size of a request.** An app sends a whole file in one request, however large it is. The 16 MB
  above are for the browser's uploads, which come in pieces.
- **No buffering of requests,** so that a large file goes on to SFE as it arrives, rather than to the proxy's disk
  first.

For nginx, add this location beside `location /`, in the same `server`:

```nginx
    location /dav/ {
        proxy_pass http://localhost:8080;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        client_max_body_size 0;
        proxy_request_buffering off;
        proxy_read_timeout 120s;
    }
```

For Apache, add `LimitRequestBody 0` in the `VirtualHost`: since Apache 2.4.54, Apache refuses requests larger than
1 GB by default. For IIS, raise `maxAllowedContentLength` in the request filtering of the site (at most 4 GB). Caddy
and Traefik set no limit by default.

If the proxy serves SFE below a path of its own (`https://example.com/sfe/`) and removes that path before it passes
the request on, it must send the removed path in the header `X-Forwarded-Prefix` (`/sfe`). The network drive then
gives the apps addresses that work through the proxy. SFE reads this header only from a proxy that it trusts, as it
does for the other headers.

SFE's own tests of the proxies don't check these WebDAV lines yet.

## A CDN in front

A CDN (Cloudflare and the like) in front of your proxy adds a hop: the address your proxy sees is the CDN's, and the
visitor's comes before it in `X-Forwarded-For`. Two ways to give SFE the visitor's address:

- **SFE reads two hops**: `Sfe:Security:ForwardLimit` = `2`, and the CDN's published address ranges in
  `Sfe:Security:TrustedProxies` (one per entry: `Sfe__Security__TrustedProxies__0=173.245.48.0/20`, `__1`…). SFE
  then reads back through your proxy and the CDN, and stops at the first address that is neither: what a visitor
  writes in the header themselves is never taken. Keep the list of ranges up to date.
- **Your proxy takes the visitor's address** from the CDN, for the CDN's addresses only, and passes that on. With
  nginx:

```nginx
# The CDN's published address ranges, one line each:
set_real_ip_from 173.245.48.0/20;
real_ip_header CF-Connecting-IP;
# In the location, instead of $proxy_add_x_forwarded_for:
proxy_set_header X-Forwarded-For $remote_addr;
```

Without either, all the visitors coming through one CDN node share a limit of wrong passwords. Check the CDN's limits
too: requests of at least 16 MB (uploads), and a long request kept open (the change feed pings every 25 seconds).
The network drive sends each file in one request, so a CDN that limits the size of a request (many do, on their
free plans) also limits the size of the files that the apps can send.
Keep its cache to what SFE marks as cacheable (the default).

## Refused sign-ins and fail2ban

Each wrong password is a security line of the log: `Sign-in refused for admin from 203.0.113.7: wrong name or
password`. SFE itself blocks an address for an account after five failures (15 minutes) and limits sign-ins to 10 a
minute per address. To shut out an address that keeps trying, fail2ban can read SFE's log files: turn on **Also save
the log to files** ([Logs › Settings](logs.md#settings); `Sfe:Logs:WriteFiles` = `true`), then add the filter and the
jail. Both are checked against SFE's log files by its tests.

`/etc/fail2ban/filter.d/sfe.conf`:

```ini
[Definition]
failregex = ^ SEC(?: \[space \d+\])? \S+: Sign-in refused for .* from <ADDR>: wrong name or password
datepattern = ^%%Y-%%m-%%d %%H:%%M:%%S\.%%fZ
```

`/etc/fail2ban/jail.d/sfe.local`, with `logpath` your logs folder (`data/logs` by default, `/var/lib/sfe/logs` with
the systemd unit of [Installation](../installation.md#linux-systemd); in the Docker image `/data/data/logs`, inside
its data volume, unless `SFE_LOGS_DIR` moves it):

```ini
[sfe]
enabled = true
filter = sfe
logpath = /var/lib/sfe/logs/sfe-*.log
logtimezone = UTC
maxretry = 10
findtime = 10m
bantime = 1h
```

The addresses in the log are the visitors' only when the proxy sends `X-Forwarded-For` (above): otherwise fail2ban
would ban the proxy. fail2ban's default action blocks the address on the host's own ports, where a proxy on the
host listens; for a proxy in a container, add `chain = DOCKER-USER` to the jail.

## The firewall

Open only what the proxy needs: 443 (and 80, for the certificate's renewal and the redirect to https). SFE's own port
(5080, 8080 in Docker) stays closed to the outside: listen on `localhost` only ([Network
address](../installation.md#network-address)), or in Docker publish it on `127.0.0.1` ([above](#in-docker)). With
ufw, for instance:

```sh
ufw default deny incoming
ufw allow 22/tcp      # your own access
ufw allow 80/tcp
ufw allow 443/tcp
ufw enable
```

Docker's published ports pass by ufw: a port published on every interface (`8080:8080`) is open whatever ufw says.

## Afterwards

Open the administration overview: the [exposure check](README.md#exposure-check) lists what SFE still sees, such as a
proxy that doesn't send the headers, plain http from the internet, or **Use https only** still off. Some points
need a few requests through the proxy first: visit SFE from outside, then reload the overview.
