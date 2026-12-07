# Configuration

Most settings can be changed while SFE runs, on the [administration page](administration/README.md). This page is
about the configuration files, which also hold what the web page may never change.

## Where settings come from

Everything lives in `appsettings.json` (next to the executable in a package, `src/Sfe.Api/` from source), read in this
order, each one overriding the ones before:

1. `appsettings.json`: neutral defaults (library root `~`, SQLite in `data/`, `ffmpeg` from the `PATH`);
2. `appsettings.Local.json`, when it exists: your own machine's values, kept out of git and of the portable packages;
3. `appsettings.{Environment}.json` (e.g. `appsettings.Development.json` with `dotnet run`);
4. `data/installation.json` (`Sfe:InstallationFile`): what the [setup page](first-start.md#the-setup-page) and
   [Administration › System › Installation](administration/system.md#installation) saved: the library folder
   (`Sfe:Root`), the listening address (`Urls`), ffmpeg (`Sfe:Thumbnails:FfmpegPath`), the mode (`Sfe:Mode`), https
   only (`Sfe:Security:RequireHttps`) and the name on the network (`Sfe:LocalName:*`).
   Written by SFE, not meant to be edited (except `Sfe:Mode`, to go back from External to Local);
5. environment variables (`Sfe__Root=D:\Media`, `ConnectionStrings__Sfe=...`), then the command line
   (`--Sfe:Root=D:\Media`). A value set here can't be changed from the web: the installation page shows it locked.

Relative paths (thumbnail cache, SQLite file, data files) are relative to the application folder; a leading `~` is the
home folder.

Values saved on the administration page take precedence over these files, at several levels (server, space, user):
see [Settings by level](reference/settings-levels.md).

**Only in the configuration**, because they decide which programs run or where data lives: the thumbnail cache folder,
the database, and everything about the setup, sign-in and spaces' storage. The library folder, the
listening address and the ffmpeg path are the exception: they can also be changed on the installation page, which asks
for the setup code first (only whoever runs the server knows it). On an **External** server (`Sfe:Mode`) the library
folder and ffmpeg are set here only.

## Main settings

| Setting | Notes |
|---|---|
| `Sfe:Mode` | `Local` (SFE on this computer, for its administrators) or `External` (opened by other people); chosen at the setup, see [Installation](administration/system.md#installation). None set = `Local`; an unknown word counts as `External` |
| `Sfe:LocalName:Enabled` | Default `false`; `true` announces SFE on the local network as `<name>.local` (mDNS and DNS-SD `_http._tcp`), on an External server that listens on a private address, never in a container. Read at start; also **Give SFE a name on the network** on the [installation page](administration/system.md#installation) |
| `Sfe:LocalName:Name` | Default `sfe`: the name announced, without `.local`. Letters, digits and hyphens, up to 63 |
| `Sfe:Root` | The library folder of the first space. `V:` is treated as `V:\`; `/srv/media` or `~/Videos` on Linux |
| `ConnectionStrings:Sfe` | The first space's index. Add `TrustServerCertificate=True` for SQL Express; PostgreSQL: `Host=…;Database=…;Username=…;Password=…` |
| `Sfe:Database:Provider` | `SqlServer`, `Sqlite` or `Postgres` (see [Database](#database)) |
| `Sfe:Thumbnails:CacheDirectory` | Thumbnails and trickplay |
| `Sfe:Thumbnails:FfmpegPath` | Default `ffmpeg` (found on the `PATH`) |
| `Sfe:DataServer` | Optional web server already publishing the library ([Playback › Streaming](administration/playback.md#data-server)). The only other site SFE's pages may load pictures and media from |
| `Sfe:SettingsFile` | Where the administration page saves (see [below](#the-settings-file)) |
| `Sfe:Backup:SqlServerFolder` | SQL Server only: where the database server writes the [backups](administration/system.md#backup) (as it sees it); empty = its default backup folder |
| `Urls` | Listening address, default `http://*:5080` (portable packages: `http://localhost:5080`) |
| `Sfe:InstallationFile` | Where the installation page saves (default `data/installation.json`); see [above](#where-settings-come-from) |
| `Sfe:OpenBrowser` | Portable packages started by hand open the app in the browser (default `true`; never as a service). Also in [System › Start-up](administration/system.md#start-up); `--no-browser` on the command line wins |
| `Sfe:PublicAddress` | The address where people open SFE (`https://files.example.com/`). With it, the password reset messages also carry a link to the page that takes the code. SFE never takes this address from a request. Also in [System › E-mail](administration/system.md#e-mail) |
| `Sfe:FastSignIn` | The browser opened at start signs the only server administrator in with a one-time link (default `false`). Also in [System › Start-up](administration/system.md#start-up); see [Fast sign-in](first-start.md#fast-sign-in) |

## Sign-in, accounts and spaces

| Setting | Notes |
|---|---|
| `Sfe:Setup:Code` | The setup code the first administrator is created with (at least 12 characters), and that confirms each [update](upgrading.md#the-update-page-137-and-later) and the installation page. Empty: SFE makes one. See [First start](first-start.md) |
| `Sfe:Setup:CodeFile` | Where SFE keeps the code it made when `Sfe:Setup:Code` is empty (default `data/setup-code.txt`) |
| `Sfe:Setup:LocalWithoutCode` | A new install (no account yet) is set up without the code from a browser on the server's own computer, through the [setup link](first-start.md#on-the-servers-own-computer-no-code-with-the-setup-link) SFE opens or shows in its console (default `true`). `false` asks for the code there too |
| `Sfe:Setup:Recover` | `true` opens the setup page again to reset a lost administrator password (with the code); turn it off afterwards |
| `Sfe:Security:AnonymousGuests` | Default `true`: spaces may let visitors in without an account; `false` forbids it everywhere. Always off while `Sfe:Mode` is `Local` |
| `Sfe:Security:SessionDays`, `MinimumPasswordLength`, `MaxFailedSignIns`, `LockoutMinutes`, `SignInsPerMinute` | Sign-in: 30 days, 8 characters, after 5 failures to an account from one address that address waits 15 minutes before trying it again (others still sign in), 10 attempts per minute and address |
| `Sfe:Security:RequireSecondStep` | Default `None`; `Administrators` (server administrators and members of a space's Administrators) or `Everyone` (every local account): who must have a [second step at sign-in](administration/my-account.md#second-step-at-sign-in). One without is taken to a page turning it on and reaches nothing else until it does; programs using access tokens aren't concerned. Only in the configuration |
| `Sfe:Security:AdministratorMinimumPasswordLength` | Default `12`: the shortest new password of a server administrator or a member of a space's Administrators group. Every new password is also refused when it is one of the 10 000 most used or the account's name ([Password](administration/my-account.md#password)) |
| `Sfe:Security:AccountLockoutFailures` | Default `50`: failures to a local account from all addresses together, after which the account itself is locked for `LockoutMinutes`; `0` never. A browser that signed in to the account before is not locked out by it ([Signing in](user-guide/signing-in.md#the-sign-in-page)) |
| `Sfe:Security:LinksOutsideLibrary` | What a link in a library (symbolic link, junction) leading **outside** it allows: `Follow` (read and written through, e.g. a drive added to a library by a link; the default of installs made before 2.0) or `ReadOnly` (browsed, played and downloaded, but nothing is created, changed, renamed, moved away or deleted behind it; what a new install's setup writes in `data/installation.json` since 2.0, unless the configuration says otherwise). Use `ReadOnly` when other people can put links in a library folder outside SFE (a network share, SFTP, a shared computer): a link would otherwise let SFE's users write wherever the server's account can |
| `Sfe:Security:LinkTargets` | With `ReadOnly`: folders outside the libraries that links may still be written through (full paths, `Sfe__Security__LinkTargets__0=D:\Media2`) |
| `Sfe:Security:TrustedProxies` | Reverse proxies on other computers (addresses or networks like `10.0.0.0/8`) whose `X-Forwarded-For`/`X-Forwarded-Proto` are believed; one on this computer always is. See [Putting SFE on the internet](administration/internet.md#the-reverse-proxy). [Proxy sign-in](administration/proxy-sign-in.md) believes its header only from the proxies named here (this computer too only when named) |
| `Sfe:Security:ForwardLimit` | Default `1`: how many proxies in a row SFE reads the visitor's address back through. `2` for a CDN in front of a proxy on this computer, with the CDN's address ranges in `TrustedProxies`; a hop not trusted ends the reading. 1 to 10. See [A CDN in front](administration/internet.md#a-cdn-in-front) |
| `Sfe:Security:RequireHttps` | Default `false`; `true` when the app is only used over https: secure cookie, HSTS. Read at start; also **Use https only** on the installation page (`data/installation.json`) |
| `Sfe:Security:KeysDirectory` | Keys signing the sign-in cookies and the external players' links (default `data/keys`); keep it, or everyone is signed out. Whoever reads it signs in as anyone: on Linux and macOS SFE creates it for its own account only, and warns in its log at start when an existing one is readable by others (`chmod -R go-rwx` closes it) |
| `Sfe:Security:AccessTokens:Enabled`, `MaxLifetimeDays`, `MaxPerAccount` | Personal access tokens, for programs calling the [API](reference/api.md) as an account (made on [My account › Access tokens](administration/my-account.md#access-tokens); settings page: [Spaces & accounts › Token settings](administration/spaces-and-accounts.md#access-tokens)): allowed (default `true`; `false` stops those already made), their longest life (default `365` days; `0` no limit, at most `3650`), how many an account holds at once (default `20`, `1` to `1000`). Server settings; `Sfe:Locked` (`security.accessTokens.*`) fixes them |
| `Sfe:Shares:Enabled`, `MaxDays`, `RequirePassword`, `MaxItems`, `MaxDropMegabytes` | Public shares, links that people without an account can open (Administration › Spaces & accounts › Public link settings). These settings decide whether the accounts of a space may make such links (default `false`; turning it off stops the links already made, which are kept), the longest life of a link when it is made or changed (default `0`, no limit; at most `3650` days), whether every link needs a password (default `false`), how many files and folders one link may give (default and highest `1000`), and the largest total, in megabytes, that a link that receives files may take (default `10240`; `0`: no maximum, each link still has its own; at most `1048576`). They are settings of each space, and they apply only in External mode; `Sfe:Locked` (`shares.*`) fixes them |
| `Sfe:WebDav:Enabled` | The space as a network drive: WebDAV clients open it at `/dav/<space>/`, signing in with the account's name and an access token as the password (default `false`). Only accounts with the right `files.webdav` may use it, and access tokens must be allowed. A setting of each space; `Sfe:Locked` (`webDav.*`) fixes it |
| `Sfe:WebDav:MacMetadata` | What the network drive does with the files that macOS Finder writes beside each file (`._name`) and in each folder (`.DS_Store`): `Discard` (the default) tells Finder that they were saved but never writes them, so no other app sees them and Finder tags are lost; `Keep` saves them like any other file. A setting of each space |
| `Sfe:WebDav:LockMinutes` | How long a lock taken through the network drive lasts at most, in minutes, from 1 to 1440 (default `60`). An app that asks for a longer lock, or for one without an end, gets this length, and it renews the lock to keep it. A setting of the server |
| `Sfe:Security:Directories` | Directories checking passwords, in order (empty = local accounts only; see [Directories](administration/spaces-and-accounts.md#directories-ldap)) |
| `Sfe:Rights:Disabled` | Rights nobody gets, not even administrators (e.g. `tracking.duplicatesRemove`, `files.*`; `folder:write` = every right that changes files, `kind:write` = every right that changes anything); see [Rights](reference/rights.md) |
| `Sfe:Locked` | Settings nobody can change from the web, at any level (e.g. `player.*`); see [Settings by level](reference/settings-levels.md) |
| `Sfe:Tenants:UseAllowedRoots` | `true` lets new spaces be created in the folders of `Sfe:Tenants:AllowedRoots` instead of inside `Sfe:Root` only (default: `false`; left out, it counts as `true` when the list is set, as on earlier installs) |
| `Sfe:Tenants:AllowedRoots` | Folders new spaces may be created in while `Sfe:Tenants:UseAllowedRoots` is on |
| `Sfe:Tenants:ConnectionString` | Index of a new space, `{tenant}` standing for its short name; default next to the first space's |

## Settings also on the administration page

These have a default in `appsettings.json` and can be changed on the page named; the page describes each one.

| Setting | Page |
|---|---|
| `Sfe:Appearance:Theme` (`System`, `Dark`, `Light`) | [Interface › Appearance](administration/interface.md#appearance) |
| `Sfe:Branding:Name` (up to 40 characters), `Accent` (`#rrggbb`) | [Interface › Branding](administration/interface.md#branding) |
| `Sfe:Reading:Theme` (`app`, `light`, `sepia`, `dark`), `CustomFont`; `Sfe:Reading:Prose:…` and `Sfe:Reading:Code:…`: `Font` (`literata`, `atkinson`, `jetbrains-mono`, `system-serif`, `system-sans`, `system-mono`, `custom`), `Size` (10–32), `LineHeight` (1.2, 1.35, 1.5, 1.65, 1.8, 2), `Width` (0, 60, 72, 80, 100, 120), `Padding` (0, 8, 16, 24, 32, 48, 64), `Wrap`, `LineNumbers` | [Interface › Appearance](administration/interface.md#reading-text-files) |
| `Sfe:Browse:DefaultPageSize`, `MaxPageSize`, `FolderPictures`, `StartPage` (`Dashboard`, `Home`, `Root`), `Dashboard` (the [dashboard's cards](user-guide/browsing.md#arranging-the-dashboard), arranged from its page), `LiveChanges`, `CopyPaths`, `ShowResolution`, `ShowDuration`, `ResolutionMark`, `ImageHighResolutionPixels`, `VideoHighResolutionPixels` | [Interface › Browsing](administration/interface.md#browsing) |
| `Sfe:Search:DefaultPageSize`, `MaxPageSize`, `Explain`, `HistorySize` | [Interface › Search](administration/interface.md#search) |
| `Sfe:Player:SeekSeconds`, `Loop`, `ExternalUrl`, `ExternalName`, `LinkLifetimeMinutes`, `Flash` | [Playback](administration/playback.md) |
| `Sfe:Streaming:Mode` (`Fallback`, `Always`, `Off`), `MaxStreams`, `Quality`, `MaxHeight`, `CopyVideo` | [Playback › Videos converted by the server](administration/playback.md#videos-converted-by-the-server) |
| `Sfe:Scan:IgnoredDirectories`, `IgnoredFiles`, `ExcludedFolders`, `Sfe:ShowHiddenItems` | [Scanning › What to scan](administration/scanning.md#what-to-scan) |
| `Sfe:FileTypes:Images`, `Videos`, `Audio`, `Text` | [Scanning › File types](administration/scanning.md#file-types) |
| `Sfe:Scan:ComputeHashes`, `ReadResolution`, `IndexWhenListed`, `Parallelism` | [Scanning › Indexing](administration/scanning.md#indexing) |
| `Sfe:Tags:SidebarCount`, `RecordHistory`, `SidebarPopular`, `SidebarSearched`, `SidebarLucky` | [Tags › Settings](administration/tags.md#settings) |
| `Sfe:FileTracking:…` | [Duplicates & moves › Settings](administration/duplicates-and-moves.md#settings) |
| `Sfe:Thumbnails:Enabled`, `Width`, `VideoSeekSeconds`, `LargeImageKilobytes`, `SingleViewOriginals`, `AnimatedHover`, `ExcludedFolders`, `MaxConcurrency`, `TimeoutSeconds` | [Thumbnails](administration/thumbnails.md) |
| `Sfe:Trickplay:…` | [Trickplay › Settings](administration/trickplay.md#settings) |
| `Sfe:Editor:OutputFolder`, `Quality` | [Picture editor](administration/picture-editor.md) |
| `Sfe:KeepAlive:Mode`, `IntervalSeconds`, `TimeoutSeconds`, `Method` (`List`, `Touch`), `Folders` | [Keep alive](administration/keep-alive.md#settings) |
| `Sfe:Connections:Enabled` (default `true`), `Providers` (kinds allowed, e.g. `dropbox`, `google-drive`; empty = all), `Levels` (`account`, `library`, `server`) | Connections to storage outside the libraries: whether the server may make them, of which kinds and at which levels (Administration › Connections, server administrators). Nothing can be connected until a kind is configured. To forbid them for good, set `Enabled` to `false` and add `connections.*` to `Sfe:Locked` |
| `Sfe:Connections:AllowPrivateAddresses` (configuration only, default `false`) | A connection whose address a person types may reach this computer and its network. [Webhooks](administration/webhooks.md#where-sfe-may-send-messages) follow it too: with it, a webhook may also call its network, and an address may start with `http://` |
| `Sfe:Connections:AllowedHosts` (configuration only, default empty: any) | The hosts an address typed for WebDAV, Nextcloud, SFTP, FTP, S3 or a webhook may name: names (`dav.example.com`) or every name under one (`*.example.com`). On a server for others, it keeps SFE from being used to contact servers of anyone's choosing. Failed sign-ins to providers are also limited to 10 an hour per account |
| `Sfe:Connections:SessionsPerServer` (configuration only, default `4`) | The most sessions open at once to one account of an SFTP or FTP server, whatever the number of connections using it (servers limit them). Sessions are kept open 2 minutes for the next request; an operation finding them all busy waits up to a minute for one |
| `Sfe:Connections:Dropbox:AppKey` | The key of the Dropbox app you register in Dropbox's App Console (Administration › Connections); without it Dropbox is not offered. Register there the return address the server shows (`…/api/connections/oauth/callback`, as people reach the server); when it can't match, people copy the code Dropbox shows instead |
| `Sfe:Connections:Dropbox:AppSecret` (configuration only) | The app's secret, optional (sign-ins work without it). It wins over one set from the settings, which is kept in `connections/dropbox-app-secret.txt` beside the setup code, readable by the server only, never shown again and not in backups |
| `Sfe:Connections:google-drive:ClientId` | The client ID of the OAuth client (a web application) you make in Google Cloud's console (Administration › Connections); Google Drive is offered once it and its secret are set. Register there the return address the server shows (`…/api/connections/oauth/callback`, as people reach the server, `https` or `http://localhost`) |
| `Sfe:Connections:google-drive:ClientSecret` (configuration only) | The client's secret, required by Google. It wins over one set from the settings, which is kept in `connections/` beside the setup code, readable by the server only, never shown again and not in backups |
| `Sfe:Connections:Cache:MaxSizeMegabytes` (default `4096`; `0` = off), `MaxFileMegabytes` (`2048`), `MaxAgeDays` (`30`) | The cache of connections' previews, one for the whole server in `{Thumbnails:CacheDirectory}/connections`: thumbnails from the providers and files downloaded for what the server must read (videos converted, pictures the provider doesn't thumbnail). The files used longest ago go first; a larger file is never downloaded. Server settings (Administration › Settings › Connections). Never put the thumbnail cache folder inside a library or the web root: the cache then stays off |
| `Sfe:Files:PortableNames`, `WorkFolder` (`Library`, `Server`), `DeletePermanently`, `Trash:RetentionDays`, `Activity:Enabled`, `Activity:RetentionDays`, `MinimumFreeSpaceMegabytes`, `Uploads:MaxFileSizeMegabytes`, `Uploads:KeepUnfinishedHours`, `MaxArchiveMegabytes` | [File management](administration/file-management.md) |
| `Sfe:Files:Archives:MaxEntries`, `MaxDepth`, `MaxCompressedTarMegabytes`, `MaxEncryptedListEntries`, `MaxSevenZipListMegabytes`, `MaxPreviewMegabytes`, `MaxSkippedMegabytes`, `MaxCompressionRatio`, `CatalogBuilds`, `CatalogMegabytes`, `CompressJobs` | [Archives › Settings](user-guide/archives.md#settings) |
| `Sfe:Tasks:LogRetentionDays` | [Background tasks › Settings](administration/background-tasks.md#settings) |
| `Sfe:Logs:RetentionDays`, `WriteFiles` | [Logs › Settings](administration/logs.md#settings) |

## E-mail

How SFE sends e-mail to accounts (password resets and notices). Off by default. All but `Password` and `Folder` are
also on the administration page ([System › E-mail](administration/system.md#e-mail)), as server settings;
`Sfe:Locked` (`mail.*`) fixes them.

| Setting | Notes |
|---|---|
| `Sfe:Mail:Transport` | `None` (default: no mail), `Smtp`, or `Folder` (each message written as an `.eml` file to `Folder`) |
| `Sfe:Mail:Host`, `Port` | The SMTP server and its port (default `587`) |
| `Sfe:Mail:Security` | `Auto` (default: TLS on port 465, STARTTLS on any other, refused when the server can't encrypt), `StartTls`, `Tls`, or `None` (only for a relay on this computer or its network) |
| `Sfe:Mail:UserName`, `Password` | The SMTP account; empty user name: no sign-in. `Password` only here (for Docker: `Sfe__Mail__Password`); it wins over one typed on the administration page, which is kept protected beside the setup code (`mail/smtp-password.txt`), never shown again and not in backups |
| `Sfe:Mail:FromAddress`, `FromName` | The sender's address (required to send; most providers only accept their account's own) and name (default `SFE`) |
| `Sfe:Mail:ResetFor` | Which accounts can reset a forgotten password with a code that SFE mails to them: `Everyone` (default), `Users` (every account except the server administrators) or `Nobody`. Only accounts that sign in with a password kept by SFE, and that have a confirmed address, can do it |
| `Sfe:Mail:Folder` | Where `Folder` writes the messages (default `data/mail`, relative to the content root), readable by the server's account only: they hold reset codes |

## Single sign-on

Signing in with an OpenID Connect provider ([Single sign-on](administration/single-sign-on.md)). Off by default. All
but `ClientSecret` and `AllowPrivateAddresses` are also on the administration page (System › Single sign-on), as
server settings; `Sfe:Locked` (`singleSignOn.*`) fixes them. Single sign-on also needs `Sfe:PublicAddress`.

| Setting | Notes |
|---|---|
| `Sfe:SingleSignOn:Enabled` | `true` shows the button on the sign-in page (default `false`) |
| `Sfe:SingleSignOn:Name` | The provider's name on the button ("Sign in with Authentik"); empty for a generic text |
| `Sfe:SingleSignOn:Issuer` | The provider's issuer address (https); SFE reads `{Issuer}/.well-known/openid-configuration` |
| `Sfe:SingleSignOn:ClientId`, `ClientSecret` | The application that the provider made for SFE. `ClientSecret` only here (for Docker: `Sfe__SingleSignOn__ClientSecret`); it wins over one typed on the administration page, which is kept protected beside the setup code (`sso/client-secret.txt`), never shown again and not in backups. No secret: SFE signs in as a public client |
| `Sfe:SingleSignOn:Scopes` | What SFE asks for, separated by spaces (default `openid profile email`; `openid` is always added) |
| `Sfe:SingleSignOn:GroupsClaim` | The claim that lists the person's groups (`groups`); empty: SFE doesn't change anyone's groups |
| `Sfe:SingleSignOn:CreateAccounts` | `true` creates an account at a person's first sign-in (default `false`) |
| `Sfe:SingleSignOn:LinkByEmail` | `true` links a person to the one account with the same confirmed address, when the provider says that the address is verified; never a server administrator (default `false`) |
| `Sfe:SingleSignOn:AllowPrivateAddresses` | `true` lets SFE call a provider on this computer or its network (default `false`). Only here: it decides which computers the server may be asked to contact |

## Proxy sign-in

Signing in people whom a trusted reverse proxy names in a header ([Proxy sign-in](administration/proxy-sign-in.md)).
Off by default. All are also on the administration page (System › Proxy sign-in), as server settings; `Sfe:Locked`
(`proxySignIn.*`) fixes them. The header is believed only from the proxies named in `Sfe:Security:TrustedProxies`.

| Setting | Notes |
|---|---|
| `Sfe:ProxySignIn:Enabled` | `true` signs in the person that a trusted proxy names in the user header (default `false`) |
| `Sfe:ProxySignIn:UserHeader` | The header with the person's user name (default `Remote-User`; Authentik: `X-authentik-username`) |
| `Sfe:ProxySignIn:EmailHeader`, `NameHeader` | The headers with the person's e-mail address and full name (`Remote-Email`, `Remote-Name`); empty: none |
| `Sfe:ProxySignIn:GroupsHeader` | The header that lists the person's groups, separated by commas or `\|` (`Remote-Groups`); empty: SFE doesn't change anyone's groups |
| `Sfe:ProxySignIn:CreateAccounts` | `true` creates an account the first time the proxy names a person who has none (default `false`: the account must exist with the same name) |
| `Sfe:ProxySignIn:SignOutAddress` | The proxy's sign-out page, opened after a person signs out of SFE (`https://auth.example.com/logout`); empty: SFE's sign-in page |

## Libraries on a network share (keep alive)

A file server drops the connection to a share nobody used for a while (Windows file servers after 15 minutes, many
NAS sooner), and the drive or mount may be lost with it. **Keep alive** makes SFE look at each space's library folder
every few minutes, a single read of the folder's first entry however large it is, so the connection never goes idle.
It is off until you turn it on. Each space can also have its own values on the administration page
([Keep alive](administration/keep-alive.md)), which also shows how the pings go.

| Setting | Notes |
|---|---|
| `Sfe:KeepAlive:Mode` | `Off` (default), `Auto`: only folders on a network share (a `\\server\share` path, a mapped network drive, a CIFS, NFS or SSHFS mount, also through a link), or `Always`: every library folder, for a network drive SFE can't recognise |
| `Sfe:KeepAlive:IntervalSeconds` | Seconds between two looks (default 240, 10 to 3600): shorter than the file server's idle limit |
| `Sfe:KeepAlive:TimeoutSeconds` | A look taking longer counts as failed (default 30, 1 to 300) |
| `Sfe:KeepAlive:Method` | `List` (default): read the folder; `Touch`: write and delete a small file in SFE's work folder (`.sfe/keep-alive`), which always reaches the file server; only with `Sfe:Files:WorkFolder` = `Library` (otherwise it reads the folder) |
| `Sfe:KeepAlive:Folders` | More library folders to keep alive (paths from the library root), for folders reached through a link to another share |

The [log](administration/logs.md) says when keep alive starts on a folder, when a folder stops answering (once, not
at every look) and when it answers again; with `Auto` it also says when a folder is not on the network. Keep alive
keeps a connection from being dropped; it can't reconnect a drive that is already lost: reconnect it as usual
(and, for a mapped drive, as the account SFE runs as).

## Logs

What the server logs goes to its console (or the service's log) and to [Administration › Logs](administration/logs.md),
at the levels of the standard `Logging` section of `appsettings.json` (`"Default": "Information"`, and `Warning` for
`Microsoft.AspNetCore` and `Microsoft.EntityFrameworkCore`): lower a level there to see more, in both.

| Setting | Notes |
|---|---|
| `Sfe:Logs:Directory` | The logs folder, where the daily files go when the log is also saved to files (default `data/logs`, next to the database and the thumbnails); only set in the configuration |

## Metrics

The metrics page for Prometheus (`/metrics`) is described in
[Health checks and metrics](administration/monitoring.md#metrics-for-prometheus). Its settings are only in the
configuration.

| Setting | Notes |
|---|---|
| `Sfe:Metrics:Enabled` | Default `false`. `true` turns the metrics page on. When it is off, `/metrics` answers 404 |
| `Sfe:Metrics:Token` | A secret of at least 16 characters, which Prometheus sends as `Authorization: Bearer`. When it is set, anyone who sends it may read the page. When it is not set, only a program on SFE's own computer may read the page, never through a reverse proxy. A shorter token keeps the page closed |

## The settings file

The administration page saves to `Sfe:SettingsFile` (`data/settings.json` in the application folder). When that
folder isn't writable (IIS under Program Files, `/opt/sfe`), point it elsewhere, e.g.
`Sfe__SettingsFile=/var/lib/sfe/settings.json`. Values of a space and of each user are kept in the database.

## Database

- **SQLite** (`"Provider": "Sqlite"`, `"ConnectionStrings:Sfe": "Data Source=data/sfe.db"`): the simplest choice,
  especially on Linux.
- **SQL Server:** the database is created or upgraded on startup (`Sfe:Database:MigrateOnStartup`).
- **PostgreSQL** 15 or later (`"Provider": "Postgres"`,
  `"ConnectionStrings:Sfe": "Host=db;Database=sfe;Username=sfe;Password=…"`): created or upgraded on startup too, its
  tables in the schema `sfe`. The account needs to create databases (each further space has its own) and objects in
  them: simplest, give it `CREATEDB` and let SFE create its databases. If the connection string sets a `Search Path`,
  it must start with `sfe`. PostgreSQL needs ICU (the official images and packages have it). Back it up with
  `pg_dump` ([Backup](administration/system.md#backup)). An existing SQLite or SQL Server index can't be moved to it:
  start a new install there.
- **Upgrades:** an existing index gets new tables and indexes on the next start, which can take a moment on a large
  library.
- **Case sensitivity:** names are searched case-insensitively. Full paths follow the host file system: on Linux
  `photo.jpg` and `Photo.jpg` are two files. SQL Server's default collation can't index both (the scan reports an error
  for that folder), and it limits paths to 260 characters (longer ones are skipped). SQLite has neither limit;
  PostgreSQL follows the file system as SQLite does, and limits paths to 260 characters as SQL Server does.
- **Moving an index between operating systems** is not supported (it stores physical paths): rescan instead.
- Each further space has its own index: see [Spaces](administration/spaces-and-accounts.md#creating-a-space).
