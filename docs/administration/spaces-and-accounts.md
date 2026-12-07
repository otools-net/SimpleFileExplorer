# Spaces & accounts

**Administration › Spaces & accounts**: who can sign in, which spaces they see, and what they may do in each.

A **space** is one library with its own groups and accounts. Each space holds:

- **a library**: one folder of the server, with its files, index, tags, schedules, thumbnails and settings;
- **groups**: sets of [rights](../reference/rights.md), what their members may do there;
- **accounts**: people who sign in, each in one or more of its groups;
- optionally **visitors**: people without an account, with the Guests group's rights.

Server administrators (right `server.tenants`) see every space; a space's administrators (right `tenant.members`) see
their own.

Its sub-pages: **Spaces**, **Accounts**, **Groups**, **Folder access**, **Visitors**, **Public links**, **Public link
settings**, **Access tokens** and **Token settings**. Groups, Folder access and Visitors are about one space: the one you are browsing, or (server
administrators) the one picked in **Space** at the top, which the other sub-pages keep. Accounts lists every account
until a space is picked there. Each one is in the overview of the administration, so any of them is three clicks from
the library: ⋮, **Administration**, then the sub-page (on phones, the section first).

## Spaces

![Spaces](../images/admin-access-spaces.png)

Each card shows a space's folder, groups, accounts and whether visitors may come in; **You are here** marks the one you
are browsing. **Open** shows its page (a space's administrators get their own space's page at once):

![A space's page](../images/admin-access-space.png)

Its **Library** is the space's folder: its accounts see these files, each with the rights of their groups. The cards
below open the **Groups**, **Accounts**, **Folder access** and **Visitors** sub-pages about this space. **Edit space**
renames it, disables it or switches rights off in it (server administrators).

### Groups

**Groups** lists the space's groups: **New group**, and **Edit** / **Delete** for each.

![Groups](../images/admin-access-groups.png)

![Editing a group](../images/group-editor.png)

Each space has three built-in groups, and any groups you add:

| Group | Rights by default |
|---|---|
| **Administrators** | Every right of the space: everything but the server's own settings |
| **Users** | Everyday use: browse, view, download, external player, edit pictures, tag files, own settings and password |
| **Guests** | Browse, view and see tags; what visitors without an account may do |

A group's page lists every right by area with what it allows, those that only look first; **Changes things** marks a
right that changes the space (index, tags, settings, accounts) and **Changes files** one that creates, changes or
deletes files in the library ([kinds of rights](../reference/rights.md)). The **Administrators**, **Users** and
**Guests** buttons tick the rights a new space gives that group. **Members** lists its accounts. **Home folder** (optional) is
the folder **Home** opens for its members ([below](#home-folders)). **Directory group** (optional, advanced) makes its
members those of a group of an external directory ([below](#directories-ldap)). Built-in groups keep their name and
can't be deleted.

#### Home folders

![A group's home folder](../images/group-home-folder.png)

A group's **Home folder** is the folder that [Home](../user-guide/browsing.md#home-folder), at the top of the
sidebar, opens for its members who chose none of their own. Write `{user}` for each account's name: `Homes/{user}`
gives *tom* the folder `Homes/tom` (a `/` or `\` in a name is written `_`). Leave it empty for none.

- SFE never makes these folders: make them, then give each account access to its own with
  [folder access](#folder-access) (for example, Users hidden on `Homes`, each account Read & write on its folder).
- An account in several groups gets the home folder of a group made by hand before that of **Administrators** or
  **Users**, then by name. Its own choice (**Set as home folder** on a folder) goes over all of them.
- A folder renamed or moved in SFE stays the home folder: the groups' defaults and the accounts' choices follow it.
  A rename of one account's folder below a default (`Homes/tom` → `Homes/thomas`) doesn't change the default: rename
  the account too, or let it choose the folder as its own.
- The Guests group has none: visitors and guest accounts have no home folder.
- A home folder can have a [storage limit](#storage-limits).

### Visitors

![Visitors](../images/admin-access-visitors.png)

**Visitors** has a single choice. When **Let visitors browse … without an account** is ticked, anyone who reaches the server can browse the space without
signing in: the sign-in page offers a button for each such space. They get the rights of the **Guests** group, and never
a right that changes something. For someone who should sign in but only look, make a *guest account* instead. The
configuration can forbid visitors everywhere (`Sfe:Security:AnonymousGuests=false`).

A **Local** server ([Installation](system.md#installation)) has no visitors, and only its administrators sign in:
server administrators and the members of a space's **Administrators** group. Other accounts are kept, and sign in
again once the server is External; the accounts page says so while it is Local.

### Folder access

![Folder access](../images/folder-access.png)

**Folder access** lists the space's folder rules. **Folder access…** in the menu of a folder (right-click it, or the
folder you are in) opens this page with a new rule started on that folder; it is there for those who manage the space,
on the library's folders (a connection's folder rules are on its own page).

Without rules, every group's rights apply in every folder of the space. A **rule** narrows that for one folder and
everything below it, for a group (Guests included: visitors without an account) or for one account:

| Level | They… |
|---|---|
| **Hidden** | don't see the folder: it answers as if it weren't there, in listings, searches, tags, duplicates and links |
| **Read only** | see its files and use them with their rights (play, download, tag), but nothing that changes the files themselves (editing pictures, deleting duplicates) |
| **Read & write** | have their rights in full |

- **The nearest rule wins.** Hide *Private* and set *Private/Shared* to Read only again: *Private* then only shows the
  way to *Shared* (none of its own files), and everything else in *Private* stays hidden.
- **One folder deep down opens directly.** When the folders above the ones someone sees only lead one way (the top of
  the library to *Clients*, *Clients* to *Acme*), they start in *Acme*: the folders above it show greyed in the path,
  not as links. Where those folders lead several ways, they list the ways as usual.
- **Groups add up.** An account sees a folder when **any** of its groups does, and may do there what each group's own
  rights and level allow. To hide a folder from the kids, hide it from every group they are in.
- **An account's own rule only adds** to what its groups give: open one folder to one person without a new group.
- Server administrators always see everything. A space has at most 250 rules.

**New rule** picks the folder (every folder of the space, whatever rules apply to you; **Top of the library** for the
whole library), who it is for and the level. **Step by step** next to it opens the
[share-a-folder wizard](wizards.md#share-a-folder): the same, one question at a time, ending on who has access.
Each rule's list changes its level, or **Inherit (remove)** drops it. **Who has access** lists every account (and the
visitors) with whether they see the folder and may change its files, all groups and rules counted.

A rule follows the folder's path. A folder renamed or moved **outside SFE** leaves its rules behind, marked **Folder
not found**: **Re-point…** moves them to the folder's new place.

### Creating a space

![A new space](../images/space-new.png)

**New space** (server administrators) asks for a **Name** (shown in the ⋮ menu and on the sign-in page), a **Library
folder** picked inside the first space's library folder (so a space is a sub-folder of it; the server's
[configuration](../configuration.md) can allow other folders), an optional **Short name** (names its index and cache folders; it can't change later), and
whether visitors may come in. The space starts with the three built-in groups and its folder is indexed.

**Step by step** next to it opens the [new-space wizard](wizards.md#new-space): the same, one question at a time,
each explained.

- Its index goes next to the first space's (SQLite: `tenants/<short name>.db` beside the index file; SQL Server and
  PostgreSQL: the database `<database>_<short name>` on the same server, which the server's account must be allowed to
  create), or
  where `Sfe:Tenants:ConnectionString` says; its caches under `<CacheDirectory>/tenants/<short name>`.
- Thumbnail and trickplay limits (`MaxConcurrency`, `Parallelism`) are for the whole server, not per space.

### Editing a space

![Editing a space](../images/space-editor.png)

- **Disabled**: nobody can open it and its background tasks stop. Its index, tags, groups and settings are kept.
- **Rights switched off in this space**: a right ticked here is taken from everyone in this space, whatever their groups
  say; only server administrators can tick it, the space's own administrators can't give it back. Example: tick
  *Remove duplicates* on a space whose files must never be deleted from the web page. **Files read-only** ticks every
  right marked *Changes files* (people can still tag and use the space); **Read-only** ticks every right that changes
  something (marked *Changes things* too), so the space can only be looked at.
- **Delete** forgets its groups and settings but leaves its index and caches on the disk.

The first space is the configuration's (`Sfe:Root`, `ConnectionStrings:Sfe`): it cannot be deleted or disabled.

## Accounts

![Accounts](../images/admin-access-accounts.png)

Everyone who can sign in to the server, with the spaces each one sees and their groups there (server administrators;
a space's administrators see the accounts of their space).

With a space picked in **Space**, server administrators get that space's accounts instead (those in one of its
groups): **New account** (in its Users group to start with), **Add an existing account…** (an account of another space,
put in this one's Users group), **Edit**, **Remove** (from this space; the account stays) or **Delete**. **Find an account** filters the list; badges mark server
administrators, guest accounts, disabled and locked accounts, and accounts from a directory.

![Editing an account](../images/account-editor.png)

| Field | |
|---|---|
| **User name** | Typed on the sign-in page; upper and lower case don't matter |
| **Display name** | Shown in the menu instead of the user name |
| **Password** / **New password** | At least 8 characters (`Sfe:Security:MinimumPasswordLength`), 12 for an administrator (`AdministratorMinimumPasswordLength`); not one of the most used passwords nor the account's name ([Password](my-account.md#password)). A new password signs the account out everywhere. With **Ask for a new password at next sign-in** (ticked for someone else's account), the person must choose their own password before they can do anything else, so you don't keep knowing it. A guest account is never asked, because it can't change its password |
| **E-mail address** | Optional. SFE sends password resets and notices about the account to this address. An address that you set here counts as confirmed, so make sure that it belongs to this person. When the address changes or is removed, SFE sends a message about it to the old address, if the server sends e-mail ([System › E-mail](system.md#e-mail)) |
| **Kind of account** | **Regular account**: does what its groups allow. **Guest account**: can only look, whatever its groups allow, never getting a right that changes something; handy as a shared account for visitors or children |
| **Server administrator** | Every right in every space, plus the spaces themselves, every account and the server's settings |
| **Spaces and groups** | The groups it belongs to, space by space |
| **Disabled** | Can't sign in; signed out everywhere, and the links it gave out stop working. Its tags stay |

The account's **sessions** are listed in its editor (browser, address, last use), each with **End**.
**Sign out everywhere** ends every session of the account at once, as a new password would, without changing it: its
browsers and devices must sign in again and the links it gave to external players stop; its access tokens keep
working. A space's administrator can do it for an account of that space alone, as for its password.

**Send a reset e-mail** and **Make a reset code** let the person choose a new password themselves, so you never know
it. **Send a reset e-mail** is there when the account has a confirmed address: SFE mails it a code, as when the
person asks on the sign-in page. **Make a reset code** shows a code once, with a link: give it to the person by a way
that you trust. They type it on the sign-in page, under **Have a code from an administrator?**, or they open the link.
The code works once, for 24 hours, and stops working if the password changes meanwhile. A space's administrator can do
this for an account of that space alone, as for its password.

**Reset its second step** is for an account whose phone and recovery codes are lost, or whose passkeys are lost. It
removes the account's authenticator app and all of its [passkeys](my-account.md#passkeys). With **Ask them to set up a new
one at next sign-in** (ticked by default), the person must turn a new second step on before they can do anything
else. Without it, the password alone signs the account in until the person turns the second step on again. You can
also tick it for an account that has no second step, to ask for one. SFE tells the account's address, if it has a
confirmed one, of this reset and of a password that an administrator sets
([Second step](my-account.md#second-step-at-sign-in)).

**Revoke the links it gave** stops every link the account gave to external players
([Share links](my-account.md#share-links)).

A locked account (too many wrong passwords from many addresses) can be unlocked here. A locked-out server
administrator recovers the account from the sign-in page with a code the server shows where it runs
([Locked out](../first-start.md#locked-out-or-lost-administrator-password)). The last server administrator cannot be
removed.

A space's administrators only change, in accounts other spaces share, their groups in their own space; an account that
is only in their space is fully theirs.

### Storage limits

![Storage limits on the Accounts page](../images/storage-limits.png)

A storage limit sets how much an account's [home folder](#home-folders) may hold. SFE counts what each home folder
holds from the sizes in the index, and refuses what doesn't fit, with how much room is left: an upload (when it starts
and at each part), a copy or a move into the home folder, an extraction, a zip, a transfer from a connection, a save in
an editor, and a file sent through the network drive (which answers with the status 507). Only the home folder counts:
folders that the account can write in outside its home folder don't count, and neither does the trash. No account has
a limit until you set one.

- **Storage limit of each home folder**, above the list of accounts, applies to every account of the space that has a
  home folder. Leave it empty for no limit. Each row of the list shows what the account's home folder holds, and its
  limit.
- In the account editor, **Storage limit** in each space chooses **The space's default**, **No limit**, or **Its own
  limit** in gigabytes. Under it, the editor says what the home folder holds. The limit is saved with the account.

  ![The storage limit in the account editor](../images/account-quota.png)
- **Count again** counts every home folder of the space again from the index, in the background. SFE counts a home
  folder again by itself a few seconds after changes made through SFE, and after each scan that goes over it. Click
  **Count again** if files were added outside SFE and no scan has run since. Files that SFE hasn't indexed yet don't
  count.
- The files that guests send through a [link that receives files](../user-guide/sharing.md#receiving-files) count
  against the home folder that they land in. Guests are only told that the folder is full, never which folder it is
  or its limit.
- An account with a limit can't choose another home folder, because the limit counts what that folder holds. To move
  it, change the group's home folder, or remove the limit first.
- If one account's home folder is inside another's (for example `Homes` and `Homes/tom`), a file in `Homes/tom`
  counts for both, and both limits apply.

Space administrators set limits with the right `tenant.members`. For programs that use the API, the routes are
`api/v1/access/quotas` and, for one's own home folder, `api/v1/me/quota`.

## Public links

![Every public link of a space](../images/admin-public-links.png)

This page lists every public link that the accounts of the space made for people without an account, the newest
first. It needs the right **Manage public shares** (`shares.manage`), which the Administrators group has. For each
link, the page shows what it gives, who made it, whether it still works, how many times people opened it, and how
many downloads they made. The page leaves out the links to files and folders that you can't see yourself.

**End** stops a link at once, whoever made it. The server's [log](logs.md) records who ended it. Ended and expired
links stay listed for 30 days. A server administrator can tick **Show the links of every space** to see the links of
all the spaces at once.

Public links are off in a new space. You turn them on in [Public link settings](#public-link-settings). While they
are off, nobody can make a link, and the links already made are paused: they work again when public links are back
on. Public links also need SFE in External mode, because in Local mode SFE answers its own computer only. How people
make and manage their own links is described in [Sharing](../user-guide/sharing.md).

### Public link settings

![The settings of public links](../images/admin-share-settings.png)

**Public link settings** decides whether the accounts of the space may make public links, and what every link must
respect. The page needs the right **Manage public shares** (`shares.manage`). A server administrator can also set
these settings for the whole server, and lock them there, so that no space can change them
([Settings pages](README.md#settings-pages)). In Local mode, the settings are greyed out, because public links work
only in External mode.

| Setting | What it does |
|---|---|
| **Let accounts make public links** (`shares.enabled`) | When this is on, the groups that have the right **Share with people without an account** (`files.share`) can make links. By default, it is off. |
| **Longest life of a link (days)** (`shares.maxDays`) | A link must stop working within this many days. 0, the default, lets a link work until its owner ends it. |
| **Require a password on every link** (`shares.requirePassword`) | When this is on, nobody can make or change a link without giving it a password. By default, it is off. |
| **Most items in one link** (`shares.maxItems`) | This is how many files and folders one link can give, when someone shares a selection or the results of a search. The default is 1000, which is also the highest value. |
| **Most that a link can receive (MB)** (`shares.maxDropMegabytes`) | This is the largest total that the owner of a [link that receives files](../user-guide/sharing.md#receiving-files) can choose for it. The default is 10240 (10 GB). 0 means that there is no maximum, but each link still has its own total. SFE checks it when someone makes or changes a link. The largest file of any upload is set in the Files settings. |

Before you turn public links on, keep in mind what they mean:

- **People without an account see your files.** Anyone who has a link can open it without signing in, so a link
  works for whoever receives it. Give the right to share only to the groups that need it, and end the links that
  nobody needs any more.
- **On the internet, use https only.** Over plain http, the address of a link, its password and the shared files
  cross the network in clear. The [exposure check](README.md#exposure-check) warns about this, and
  [Putting SFE on the internet](internet.md) says how to set up https.
- **A link never shows more than its owner can see.** SFE checks the owner's rights at every request, so a link
  stops working when its owner loses the right to see or to share its files, or when the owner's account is
  disabled.

The two limits and the password apply when someone makes or changes a link. Links that were made before keep their
end and their password until someone changes them. When you turn public links off, every link of the space stops
working. The links are kept, and they work again when public links are back on, unless they have ended meanwhile.

## Access tokens

![Every account's access tokens](../images/admin-access-tokens.png)

Every account's [access tokens](my-account.md#access-tokens) (right `access.tokens`: a space's administrators see
those of their space's accounts, server administrators all of them): the account each belongs to, its name and first
characters, its library and rights, its dates and the address it was last used from. Revoked and expired tokens stay
listed, faded. **Revoke** ends a token at once; **Find a token** filters a long list by token or account name. Tokens
themselves are never shown again after they were made.

**Token settings** (server administrators; `Sfe:Locked` with `security.accessTokens.*` fixes them):

| Setting | |
|---|---|
| **Allow access tokens** (`security.accessTokens.enabled`) | Off: no token can be made, and those made are refused (kept, they work again once it is back on). Default on |
| **Longest life (days)** (`security.accessTokens.maxLifetimeDays`) | A new token expires after at most this many days; 0 lets a token never expire. Default 365 |
| **Tokens per account** (`security.accessTokens.maxPerAccount`) | Tokens an account may hold at once, neither revoked nor expired. Default 20 |

A space's administrators never see nor revoke a server administrator's token. Every change made with a token is in
the server's [log](logs.md), with the account and the token's name.

## Directories (LDAP)

Accounts are checked by **directories** in the order of `Sfe:Security:Directories` (empty = the local accounts only).
Only the local one exists today; the model is ready for others such as LDAP: an account coming from a directory gets a
local entry at its first sign-in (its rights and preferences hang on it), and a group with a **Directory group** name
takes that directory group's members at each sign-in. The setup's administrator always stays local, so a directory
outage never locks you out.
