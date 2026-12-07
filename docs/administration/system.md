# System

**Administration › System**: the server's version, library folder, ffmpeg and API (**About**), the library folder,
network address and ffmpeg of the installation (**Installation**), what SFE does when it starts (**Start-up**), how
it sends e-mail (**E-mail**), signing in with another server's accounts ([**Single sign-on**](single-sign-on.md)),
signing in by a reverse proxy ([**Proxy sign-in**](proxy-sign-in.md)), and backups (**Maintenance**). The videos the server converts are in
[Playback › Video streams](playback.md#video-streams).

## About

![Administration › System › About](../images/admin-system.png)

### Server

The version of SFE and the commit it was built from (also at the bottom of the ⋮ menu), the space's short name, and
the server's **Mode**, Local or External, with what it means ([what each mode allows](#what-each-mode-allows)). The
mode also shows after the version at the bottom of the ⋮ menu, for everyone; hold the pointer over it for what it
means. Server administrators (`server.settings`) also see:

- **Library folder**: where the space's library is on the server's disk (`Sfe:Root`, or the space's own folder).
- **ffmpeg**: **Found**, with where and its version, or **Not found**, with what was looked for
  (`Sfe:Thumbnails:FfmpegPath`, a path or a name looked up on the `PATH`). Without it there are no video thumbnails,
  trickplay, video resolutions and durations, nor [converted videos](playback.md#videos-converted-by-the-server); pick its
  folder in [Installation](#installation).

**API reference** opens the [API documentation](../reference/api.md) (right `system.apiDocs`).

## Maintenance

![Administration › System › Maintenance](../images/admin-system-maintenance.png)

Shown to those with the right to download backups or to run a server command.

### Backup

**Download a backup** (right `server.backup`, server administrators) saves a zip file with:

- `databases/`: the accounts, spaces and the first space's index (the database of `ConnectionStrings:Sfe`), and the
  index of every other space (`databases/tenants/`): tags, schedules, task history;
- `config/`: `settings.json` (what the administration pages saved), the `appsettings*.json` files of the server,
  and the [branding](interface.md#branding)'s logo and sign-in picture in `config/branding/` when they are set;
- `manifest.json` (where each file came from, and the version the databases belong to) and a `README.txt`.

Thumbnails and trickplay are left out: they are made again when needed. The file holds password hashes and connection
strings: keep it somewhere safe. The server's keys (`data/keys`) are not in it: restored on a server without them,
everyone signs in again, connections ask for their sign-in again, and second steps at sign-in no longer work (an
administrator turns an account's off, and a server administrator's own through the console's recovery). The [update page](../upgrading.md#the-update-page-137-and-later) offers the same
backup, with the setup code, before an update.

SQLite databases are copied while the app keeps working. On SQL Server, SFE asks the database server for a backup
(`BACKUP DATABASE … WITH COPY_ONLY`, which leaves your own backup chain alone) into `Sfe:Backup:SqlServerFolder` (default:
the server's backup folder), then adds the `.bak` file to the zip when SFE can read that folder; otherwise the zip's
README says where the backup was left on the database server. PostgreSQL has no backup SFE can ask the server for:
the zip names each database and its README says to save them with `pg_dump` (e.g.
`pg_dump -Fc -h <host> -U <user> sfe > sfe.dump`, then the same for each further space's `sfe_<short name>`).

To restore: stop SFE, put the files back where `manifest.json` says (SQLite: replace the `.db` file and delete the
`-wal` and `-shm` files next to it; SQL Server: `RESTORE DATABASE` from the `.bak`; PostgreSQL: `pg_restore` into
an empty database of the same name), then start the version the
databases belong to.

## Installation

![Administration › System › Installation](../images/admin-system-installation.png)

The settings of the [setup page](../first-start.md#the-setup-page)'s second step, for server administrators
(`server.settings`). They decide where data lives and which program runs, so the page first asks for the **setup code**
(the one in `data/setup-code.txt` in SFE's folder, or the one the configuration sets), as the
[update page](../upgrading.md#the-update-page-137-and-later) does; it stays unlocked for an hour. Both are needed: a
signed-in server administrator without the code can't use it, nor can anyone with the code alone.

- **How SFE is used** (`Sfe:Mode`; side by side in [what each mode allows](#what-each-mode-allows)):
  - **Local**: SFE on your own computer. Only that computer opens it (at `http://localhost:<port>`), only
    administrators sign in (server administrators and members of a space's Administrators group), and no space is
    open to visitors without an account. Other devices get a page saying so, where the server administrator can sign
    in and switch to External with the setup code:

    ![The page other devices get from a Local server](../images/local-only.png)
  - **External**: other people open SFE from their devices, over the network or the internet. The first space's
    library folder and ffmpeg are then set in the server's configuration only (`Sfe__Root` and
    `Sfe__Thumbnails__FfmpegPath` in its environment, or `Sfe:Root` and `Sfe:Thumbnails:FfmpegPath` in
    `appsettings.json`): the page shows them without a way to change them, whoever signs in. New spaces still get
    their folders inside the library folder, or the other folders only the configuration allows. Fast sign-in is off.

  Local can only be chosen from a browser on the server itself (`http://localhost:<port>`). The page switches from Local
  to External, but never back: an External server returns to Local only in its configuration (`Sfe:Mode` in
  `data/installation.json`, or the environment). An install from before 1.76 has no mode chosen yet and counts as
  Local. Switching to External keeps the folder and ffmpeg saved so far; a new folder or ffmpeg can't be saved together
  with the switch.
- **Library folder**: the first space's folder (`Sfe:Root`), picked by clicking through the server's drives and folders.
  Saving starts the libraries again on it at once. Another folder makes the space show other files: the next scan
  treats the files of the old folder as gone (tagged ones are kept as [moved files](duplicates-and-moves.md) for a while,
  and found again if the new folder holds them). Other spaces keep their own folder.
- **Who can open SFE**: **Only this computer** (`http://localhost:<port>`) or **The other devices on my network too**
  (`http://*:<port>`), and the port. It applies once SFE starts again (the page says so). A Local server only shows
  the port: it answers this computer only.
- **Use https only** (`Sfe:Security:RequireHttps`, External servers): once people open SFE over https, through a
  [reverse proxy](internet.md#the-reverse-proxy). The sign-in cookie is then
  never sent over plain http, and browsers are told to keep to https. It applies once SFE starts again (the page says
  so); opened over http, the page warns that signing in there will stop working. SFE never turns it on by itself: the
  [exposure check](README.md#exposure-check) proposes it when visitors use https.
- **Give SFE a name on the network** (`Sfe:LocalName:Enabled`, off by default; External servers that listen on the
  network): phones and computers at home can then open SFE at `http://sfe.local:<port>` instead of its address. You
  can choose the name (`Sfe:LocalName:Name`): letters, digits and hyphens, up to 63 of them. SFE answers the questions
  that devices send on the local network to find a name (mDNS, the way phones and computers find printers at home),
  and it also tells apps that look for web servers that SFE is there (`_http._tcp`). It applies once SFE starts
  again. Below the box, the page says what SFE does with the name since it started:
  - SFE answers only on the network cards that have a private address (`192.168.x.x`, `10.x.x.x`,
    `172.16.x.x`–`172.31.x.x`) on which SFE listens, and only to devices of the same network. It never answers on a
    public address.
  - Every device on the network can then see that SFE is there, so the [exposure check](README.md#exposure-check)
    mentions the name while it is announced.
  - If another device already answers for the name, SFE doesn't announce it and writes a warning to the
    [log](logs.md). Choose another name, then start SFE again.
  - SFE doesn't announce the name in Local mode, because other devices can't open SFE then, nor when it runs in a
    container such as Docker, because multicast rarely gets out of a container.
  - Most phones and computers find names that end in `.local`: Windows 10 and later, macOS, iPhone, Linux with
    Avahi, and recent Android phones. Some older Android phones don't, so use the address there.
- **ffmpeg**: **Found** with its path and version, or **Not found**. Type its program or folder, or **Browse** to the
  folder it was unzipped to (its `bin` folder is found too); empty = look for `ffmpeg` on the `PATH`. Saving checks it
  and starts the libraries again with it. The program must be named `ffmpeg` (`ffmpeg.exe` on Windows) and be outside
  every space's folder: whoever can add files to a library must not choose the program SFE runs.

What the page saves goes to `data/installation.json` (see [Configuration](../configuration.md#where-settings-come-from)).
A value the server's environment variables or command line set (e.g. `Sfe__Root` in a systemd unit, `--urls`) wins
over it: the page shows it with **Set by …** and can't change it.

## What each mode allows

What changes between the two modes (`Sfe:Mode`, chosen in [Installation](#installation)). Everything else works the
same in both. The server enforces each line; a setting that only one mode uses is greyed out in the other, saying so.

| | Local | External |
|---|---|---|
| Who opens SFE | This computer only, at `http://localhost:<port>`; other devices get a page saying so | Any device the address reaches (**Who can open SFE**) |
| Who signs in | Administrators only: server administrators and members of a space's Administrators group | Every enabled account |
| [Password resets by e-mail](#e-mail) | From this computer only, like every page. Only administrators can then sign in with the new password | From any device, for the accounts that **Reset by e-mail** allows |
| Access tokens | Administrators' tokens only | Every account's, with its rights |
| Visitors without an account | Never: spaces open to them are closed until the server is External | When the configuration allows them (`Sfe:Security:AnonymousGuests`) and the space opens to them |
| Library folder and ffmpeg | Chosen in Installation | From the server's configuration only (`Sfe__Root`, `Sfe__Thumbnails__FfmpegPath`) |
| New spaces | Inside the library folder (other folders from the configuration only) | Inside the library folder (other folders from the configuration only) |
| [Fast sign-in](#start-up) | When turned on in Start-up | Off (the setting is greyed out, and kept for a return to Local) |
| Setup without the code | From this computer, through the [setup link](../first-start.md#on-the-servers-own-computer-no-code-with-the-setup-link) | Only when External was chosen on that setup page; External from the configuration always asks for the code |
| Changing the mode from the web | To External | Never back to Local: only in the configuration (`Sfe:Mode`) |
| Browser opened at start | When turned on in Start-up | When turned on in Start-up |

## Start-up

![Administration › System › Start-up](../images/admin-system-startup.png)

What the portable package and the AppImage do when they are started by hand (a service never opens a browser), for
server administrators (`server.settings`). Both are settings of the whole server, on its **Whole server** tab.

- **Open the browser**: opens SFE in the computer's default browser once it is ready (`Sfe:OpenBrowser`). Starting SFE
  with `--no-browser` keeps it closed whatever this says.
- **Sign the administrator in at once** ([fast sign-in](../first-start.md#fast-sign-in), `Sfe:FastSignIn`): the browser
  opened at start signs the server administrator in without a password, with a link that works once, for a minute,
  from that computer only. Only while the server has a single administrator. Leave it off unless SFE is used on that
  computer alone. Local mode only: greyed out on an External server.

## E-mail

![Administration › System › E-mail](../images/admin-system-mail.png)

How SFE sends e-mail to accounts: the codes that confirm an address or reset a password, and notices about the
account. This page is for server administrators (`server.settings`). Settings of the whole server; all of them can also be set in the configuration
(`Sfe:Mail:…`, [Configuration](../configuration.md#e-mail)). E-mail is off until **Send e-mail** says how:

- **Through an SMTP server**: your provider's (its help gives the SMTP server and port), your router's, or a relay on
  your network. **Server**, **Port** (587 for most providers, 465 for some, 25 for a relay), **Encryption** and
  **User name** as the provider gives them. **By the port** uses TLS on 465 and STARTTLS on any other port, and
  refuses a server that can't encrypt rather than send the password in clear; choose **None** only for a relay on
  this computer or its network (the [exposure check](README.md#exposure-check) mentions it otherwise).
- **Write each message to a file**: each message is written as an `.eml` file to `data/mail` (`Sfe:Mail:Folder`),
  readable by the server's account only, for tests or another program sending them.

**Sender's address** is required either way: most providers only accept their account's own.

**Reset by e-mail** chooses which accounts can reset a forgotten password with a code that SFE mails to them: every
account (the default), every account except the server administrators, or none. An account also needs a confirmed
address ([My account › E-mail](my-account.md#e-mail)), and its password must be kept by SFE, not by a sign-in
directory. A reset doesn't skip the second step at sign-in. A server administrator can always recover their account
with a code shown on the server's console ([Locked out](../first-start.md#locked-out-or-lost-administrator-password)).

**SFE's address for links** is the address where people open SFE, such as `https://files.example.com/`. With it, the
reset messages also carry a link that opens the reset form with the name and code filled in. Without it, they carry
the code only. SFE never takes this address from a request, because a stranger could then make the links point at
their own server.

Under the settings, **Sending now** says whether mail can go with what is saved, or what is missing.

- **SMTP password**: typed here, kept protected by the server and never shown again (only whether one is set);
  **Remove password** forgets it. One in the configuration (`Sfe:Mail:Password`, for Docker an environment variable)
  wins over it. Gmail and Outlook don't take the account's password: make an *app password* in the account's
  security settings (it needs the second step turned on there) and type that. A backup doesn't carry the password:
  type it again after restoring on another computer.
- **Test message**: sends a message at once to the address typed, with the settings saved, and waits for the SMTP
  server's answer: **Sent**, or its error as it gave it (a refused login, an unknown recipient, a certificate the
  server's computer doesn't trust, no answer within 10 seconds). 5 a minute. Sent only means the SMTP server took it:
  if it doesn't arrive, look in the spam folder.

Other messages are sent in the background, one after the other: one that fails is tried again twice (after 10
seconds, then a minute), then given up with a line in the [log](logs.md). Messages still waiting when SFE stops are
not sent. Changing the password and sending a test message are written to the security log.

## Single sign-on

People can sign in with an account that they have at an OpenID Connect provider, such as Authentik, Keycloak or
Google. This page is for server administrators (`server.settings`). How to set up the provider, and what happens to
accounts and groups, is on its own page: [Single sign-on](single-sign-on.md).

## Proxy sign-in

A reverse proxy that signs people in itself, such as Authelia or Authentik, can tell SFE who the person is in a request
header. This page is for server administrators (`server.settings`). How to set up the proxy, which proxies SFE
believes, and what happens to accounts and groups, is on its own page: [Proxy sign-in](proxy-sign-in.md).
