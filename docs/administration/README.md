# The administration page

**Administration** in the [⋮ menu](../user-guide/signing-in.md#the--menu) opens the administration page: the settings,
the tag list, duplicates, accounts, background tasks, the server's log and your own account.

![The administration page](../images/admin-overview.png)

It opens on the overview: every section you may use, by group, as a card saying what it holds, with links to its
pages. The sidebar lists the same sections, **My account** first; the section open lists its pages under it. The arrow
at the top left goes back to the folder you came from, scrolled where you left it. An account that can only change its
own preferences and password goes straight to **My account**.

![A page of the administration](../images/admin-interface-browsing.png)

Breadcrumbs above the page's title say where you are (**Administration › Library › Tags › All tags**) and follow you
from page to page: click the section to open its first page, the group to see its sections on the overview, or
**Administration** for the whole overview. Under the title, a line says what the page holds; the **?** after the
title opens the part of the [help](../user-guide/help.md) about that page, in a new tab.

| Group | Section | Pages |
|---|---|---|
| Account | [My account](my-account.md) | Settings, Password, [Connections](connections.md#adding-a-connection), [Access tokens](my-account.md#access-tokens) |
| Viewing | [Interface](interface.md) | Appearance, Browsing, Search |
| | [Playback](playback.md) | Player, Streaming, Video streams |
| Library | [Scanning](scanning.md) | What to scan, File types, Indexing |
| | [File management](file-management.md) | Trash, Settings |
| | [Tags](tags.md) | All tags, Settings |
| | [Duplicates & moves](duplicates-and-moves.md) | Duplicates, Similar videos, Similar pictures, Moved files, Settings |
| Media | [Thumbnails](thumbnails.md) | previews in listings and the viewer |
| | [Trickplay](trickplay.md) | Activity, Settings |
| | [Picture editor](picture-editor.md) | where edited pictures go |
| Access | [Spaces & accounts](spaces-and-accounts.md) | Spaces, Accounts, [Access tokens](spaces-and-accounts.md#access-tokens), Token settings |
| Server | [Background tasks](background-tasks.md) | Tasks, Schedules, History, Sync jobs, [Webhooks](webhooks.md), Settings |
| | [Logs](logs.md) | Log, Settings |
| | [System](system.md) | About, Installation, Start-up, E-mail, [Single sign-on](single-sign-on.md) ([with your provider](single-sign-on-providers.md)), [Proxy sign-in](proxy-sign-in.md), Maintenance |
| | [Connections](connections.md) | Connections, Providers, Settings; [Google Drive step by step](google-drive.md) |

## Getting started

![The getting-started checklist](../images/admin-getting-started.png)

At the top of the overview (on phones, above the list of sections), **Getting started** lists the first things to set
up in a space:

- **Library folder**: the folder of the server whose files SFE shows ([Installation](system.md#installation)).
- **A group and its rights**: a group for people who may do the same things ([Groups](spaces-and-accounts.md#groups)).
- **Folder access**: folders a group may only read, or doesn't see ([Folder access](spaces-and-accounts.md#folder-access)).
- **An account** for each person who will use SFE ([Accounts](spaces-and-accounts.md#accounts); not on a Local server, where only its administrators sign in).
- **A connection**: storage elsewhere, like Dropbox ([Connections](connections.md)).
- **Ready for the internet**: nothing for the [exposure check](#exposure-check) to fix (External servers, server
  administrators).

Each one opens the page doing it, or its [wizard](wizards.md) when there is one, and is ticked **Done** by itself once
it is: a folder that exists, a group you made, a folder rule, another account in the space, a connection the space can
see. You see only the items you have the rights for. The **✕** hides the list in this browser for your account and
this space; while something is left to do, a **Getting started: 2 of 5 done** link stays in its place to show it again.
A new server's setup ends on this page.

## Exposure check

![The exposure check](../images/admin-exposure-check.png)

Below **Getting started**, server administrators see what SFE knows about how it is exposed to the internet, each
point with the setting that changes it and a link to [Putting SFE on the internet](internet.md).
On an External server it says **Nothing found** when all is well; on a Local server it only shows when something is
wrong. What it can find:

- **A reverse proxy that doesn't say who its visitors are** (nginx with only `proxy_pass`, for instance): every
  visitor of the internet then counts as the server's own computer, shares one limit of wrong passwords and gets a
  sign-in cookie that isn't marked secure. Add the forwarding headers to the proxy (the security log names the
  public address and the lines). This one also shows on a Local server, which such a proxy opens to the internet.
- **Plain http from the internet**: someone reached SFE over http from a public address, so passwords travel in
  clear. Put a reverse proxy with https in front.
- **https not required**: visitors use https but **Use https only** is off ([Installation](system.md#installation)
  turns it on).
- **Public links without https**: a space lets its accounts make public links, but SFE doesn't require https. Over
  plain http, the address of a link, its password and the shared files cross the network in clear. Turn on **Use
  https only**.
- **Spaces with public links** (named): people without an account can open the links that the accounts of these
  spaces make. Check which groups may share, and end the links that nobody needs any more
  ([Public link settings](spaces-and-accounts.md#public-link-settings)).
- **Proxy sign-in without a trusted proxy, or trusting whole networks**: [Proxy sign-in](proxy-sign-in.md) is on, but
  `Sfe:Security:TrustedProxies` names no proxy (so nobody can sign in that way), or it names whole networks (every
  computer in them could sign in as anyone). Name only the proxy's own address.
- **Proxy sign-in** (with its user header): a trusted proxy can sign people in by naming them in a header. Make sure
  that people reach SFE only through that proxy.
- **The metrics page with a token**: anyone who sends the token of the [metrics page](monitoring.md#metrics-for-prometheus)
  can read it, from any computer. Keep the token secret, and don't let your reverse proxy pass `/metrics` to the
  internet.
- **Any host name** (`AllowedHosts` is `*`), **spaces open to guests** (named), **links followed out of the libraries**
  (`Sfe:Security:LinksOutsideLibrary` is `Follow`), **the Windows service running as Local System**, **an old ffmpeg**
  (its source two years old or more), **administrators without a second step at sign-in**
  (`Sfe:Security:RequireSecondStep` requires one), **e-mail sent unencrypted** to an SMTP server on another computer
  (Encryption is None on [System › E-mail](system.md#e-mail): the SMTP password and reset codes cross the network in
  clear), **a name announced on the local network** (**Give SFE a name on the network** on the
  [Installation](system.md#installation) page): choices that are fine at home, worth a second look on a server for
  others.

The points about requests (a proxy, http, https) are what SFE saw since it started; the others come from its
configuration, and are also written to the [security log](logs.md) at start.

## Open on your phone

![The Open on your phone card](../images/admin-phone-code.png)

After **Getting started** and the exposure check, the **Open on your phone** card shows a QR code of SFE's address. Point your phone's camera
at it to open SFE on the phone. The phone must be on the same network as the computer.

The code holds the address that you opened SFE at in this browser. If that address is `localhost`, a phone can't use
it, so the card shows the addresses that the server has on your local network instead (only server administrators
see them). When there are several, choose the one that your phone can reach: usually the one on your home network. If SFE
announces a name on the network ([Installation](system.md#installation)), its address (`http://sfe.local:<port>`)
comes last in the list.
The code is drawn in your browser, and nothing is sent to another site.

There is no code in these cases, and the card says why:

- **The server is in Local mode.** A Local server answers its own computer only. To open SFE on a phone, switch to
  External mode on the [Installation](system.md#installation) page.
- **SFE listens on this computer only.** Under **Who can open SFE** on the [Installation](system.md#installation)
  page, choose **The other devices on my network too**, then start SFE again.
- **SFE couldn't find an address on the local network**, for example when it runs in Docker. Open SFE in this browser
  with the computer's network address instead of `localhost`, and the card shows the code of that address.

Any account can also show a code of the page it is on, with **Open on your phone…** in the
[⋮ menu](../user-guide/signing-in.md#the--menu).

Addresses of pages that moved (a bookmark of the old **System › Video streams**, now **Playback › Video streams**)
still open them.

Each page shows only to the accounts with its [right](../reference/rights.md): an account without any right to change
something sees only **My account**, a visitor without an account no administration page at all.

## Finding a setting

![Searching the administration page](../images/admin-search.png)

The box above the sections finds the settings and pages whose name, description or choices hold every word you type
(upper or lower case and accents don't matter; a setting's configuration key, like `browse.defaultPageSize`, works
too). What is found replaces the sections while you type, the names first, each with where it is
(**Interface › Browsing › Resolution and duration**). Click one, or press **Enter** for the first, to open its page: a
setting is scrolled into view, briefly highlighted and ready to change, the full view shown when it is one of the less
used ones. The **✕** in the box, or **Esc**, empties it and brings the sections back. Only what you are allowed to see is searched.

[Wizards](wizards.md) are found the same way, listed under **Wizards** (search **new space**, or **wizard** for all
of them): they do an administration job step by step.

## Settings pages

- Each setting has a description under it.
- Changes on several pages are kept together until **Save** in the bar at the bottom. A dot marks the sections and
  pages with unsaved changes, **Discard** drops them, and leaving the page asks first.
- Saved values apply right away, for everyone using the space, and take precedence over `appsettings.json` and
  environment variables. **Reset to defaults** goes back to those.
- Under each setting, a line says what it does; a **?** next to its name opens a longer explanation (examples,
  exceptions) when there is one.
- Errors are shown next to their fields, and their sections and pages are marked in red.
- The page shows the most used settings; tick **Show all settings** in the bottom bar for the others (each browser
  remembers the choice).
- Server administrators choose with the tabs at the top of a settings page whether they edit **This space** or the
  **Whole server** (the defaults of every space), and can **lock** a setting for the levels below: see
  [Settings by level](../reference/settings-levels.md). Changes made in one tab are kept while the other shows (a dot
  marks the tab); **Save** saves both tabs, the whole server's first, and **Discard** forgets both. When the values of
  a tab are refused, that tab opens with its errors; the other tab's saved changes stay saved.
- Only the settings you changed are saved: a space keeps following the server for the others, even if someone changed
  the server's settings while your page was open.
- A setting you can't change says why: set by the configuration, locked by the server or the space, a server setting,
  or not your section.

Some settings are never on this page, because they decide which programs run or where data lives: the library root,
the thumbnail cache folder, the database, the ffmpeg path, and everything about the setup and
sign-in. Set them in the [configuration](../configuration.md).

## On a phone

<img src="../images/phone-admin.png" alt="The administration page on a phone" width="300">
<img src="../images/phone-admin-section.png" alt="A section on a phone, with its breadcrumbs and pages as chips" width="300">

On phones the page opens on the list of sections, with the search box at its top, each one then a page of its own with a
back arrow to the list and its pages as chips at the top, on one line that scrolls sideways when they don't all fit
(the page shown is scrolled into view). The breadcrumbs leave the group out there, and **Administration** in them returns to the list
of sections.
