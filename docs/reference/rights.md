# Rights

Every function and every setting needs a right; what you don't have is hidden, and the server refuses it anyway. Rights
are given by the groups of a space ([Spaces & accounts](../administration/spaces-and-accounts.md#groups)). Rights marked
"no" are never given to guests (visitors without an account, and guest accounts).

Each right is of one of two kinds (column **Kind**):

- **Read**: it only looks (browse, play, download, see duplicates, read the logs…).
- **Write**: it changes something. **Write (files)** marks the rights that create, change or delete the library's
  files on disk; the other Write rights change the space (its index, tags, settings or accounts) or your own account,
  never the files. The group editor marks them **Changes files** and **Changes things**.

| Right | Allows | Kind | Guests | Default groups |
|---|---|---|---|---|
| `library.browse` | browse, search, see the scan's progress, [properties](../user-guide/managing-files.md#properties) of files and folders | Read | yes | all |
| `files.view` | open pictures, play videos and audio, thumbnails, trickplay | Read | yes | all |
| `files.download` | download files, [several files or a folder as a zip](../user-guide/managing-files.md#download-several-files-or-a-folder), a file's [checksum](../user-guide/managing-files.md#properties) | Read | yes | Administrators, Users |
| `files.external` | open files in an external player (a link of its own) | Read | yes | Administrators, Users |
| `files.share` | give links to files and folders that people without an account can open, once public shares are on in the space | Write | no | Administrators, Users |
| `shares.manage` | turn public shares on or off for the space, and see and end the links that its accounts gave | Write | no | Administrators |
| `files.webdav` | open the space's files as a network drive (WebDAV) with an access token, once WebDAV is on in the space; reading also needs `files.view` and `files.download` | Read | no | Administrators |
| `files.copyPaths` | copy full paths (shows the server's folders) | Read | no | Administrators |
| `files.edit` | edit pictures (crop) and save the result as a new file | Write (files) | no | Administrators, Users |
| `files.stream` | play videos converted by the server (ffmpeg) when the browser can't play them | Read | yes | Administrators, Users |
| `files.markers` | add, rename and remove the [markers](../user-guide/video-player.md#markers-and-a-b-loop) of a video that everyone who sees it sees (one's own markers need `account.playback`) | Write | no | Administrators, Users |
| `files.createFolders` | [create folders](../user-guide/managing-files.md#new-folder) | Write (files) | no | Administrators |
| `files.rename` | [rename files and folders](../user-guide/managing-files.md#rename) | Write (files) | no | Administrators |
| `files.move` | [move files and folders](../user-guide/managing-files.md#move-and-copy) (at the place they leave, the folder they go to, and everywhere inside a folder) | Write (files) | no | Administrators |
| `files.copy` | [copy files and folders](../user-guide/managing-files.md#move-and-copy) into folders one may change (from folders one may only look at, too) | Write (files) | no | Administrators |
| `files.compress` | [compress files and folders into a zip](../user-guide/managing-files.md#compress-into-a-zip) saved in folders one may change (what one may download) | Write (files) | no | Administrators |
| `files.extract` | [extract archives](../user-guide/archives.md#extracting) into folders one may change (needs `files.view` and `files.download` at the archive) | Write (files) | no | Administrators |
| `files.createFiles` | [create empty files](../user-guide/managing-files.md#new-file), [save a copy of a text file](../user-guide/editing-text.md) | Write (files) | no | Administrators |
| `files.upload` | [upload files and folders](../user-guide/managing-files.md#upload) from one's computer into folders one may change | Write (files) | no | Administrators |
| `files.delete` | [move to the trash](../user-guide/managing-files.md#delete), restore from it; with `files.createFiles`, [save over a text file](../user-guide/editing-text.md#who-may-save) | Write (files) | no | Administrators |
| `files.deletePermanently` | delete for good (Shift+Delete), empty the [trash](../administration/file-management.md#trash) | Write (files) | no | Administrators |
| `tags.view` | see tags, the tag sidebar | Read | yes | all |
| `tags.assign` | tag files, folders and searches | Write | no | Administrators, Users |
| `files.rate` | give files a [rating](../user-guide/browsing.md#favourites-and-ratings), the same for everyone in the space (seeing a rating needs no right) | Write | no | Administrators, Users |
| `files.describe` | write the [description](../user-guide/descriptions.md) of files, the same for everyone in the space (reading one needs only seeing the file) | Write | no | Administrators, Users |
| `collections.edit` | make [collections](../user-guide/collections.md) of files, change one's own and share them with the space (seeing a shared collection needs only `library.browse`) | Write | no | Administrators, Users |
| `tags.manage` | create, edit, delete tags; clear the tag history | Write | no | Administrators |
| `tags.folderDefaults` | set the default tags of folders (files put there get them) | Write | no | Administrators, Users |
| `index.scan`, `index.remove` | scan; remove folders from the index | Write | no | Administrators |
| `index.exclude` | [keep folders out of scans, trickplay or thumbnails](../user-guide/scanning.md#excluded-folders), for the whole space | Write | no | Administrators |
| `tracking.duplicates`, `tracking.similar` | duplicates, similar videos and pictures | Read | no | Administrators |
| `tracking.duplicatesRemove` | remove a copy of a duplicate (to the trash) | Write (files) | no | Administrators |
| `tracking.missing` | moved files: list, relink, forget | Write | no | Administrators |
| `trickplay.manage` | trickplay activity | Write | no | Administrators |
| `tasks.view` | background tasks and their history | Read | no | Administrators |
| `tasks.run`, `tasks.schedule` | running background tasks, schedules | Write | no | Administrators |
| `sync.manage` | sync jobs: saved, changed, run (`api/sync-jobs`; a run copies with the rights of whoever runs it) | Write | no | Administrators |
| `webhooks.manage` | the space's webhooks: made, changed, tested and removed (`api/webhooks`; the server then calls the addresses that they give when files are added, a scan or sync ends, or a task fails) | Write | no | Administrators |
| `logs.view` | the [log](../administration/logs.md) of the space (server administrators: of the whole server) | Read | no | Administrators |
| `settings.interface`, `.playback`, `.scanning`, `.tags`, `.tracking`, `.thumbnails`, `.trickplay`, `.tasks`, `.logs`, `.editor`, `.files`, `.keepAlive` | the space's settings, by section ([keep alive](../administration/keep-alive.md): also its status and Ping now) | Write | no | Administrators |
| `tenant.members` | the space's accounts, groups and visitors | Write | no | Administrators |
| `account.preferences`, `account.password` | own settings and password | Write | no | Administrators, Users |
| `account.sessions` | sign out everywhere: end one's other sessions at once | Write | no | Administrators, Users |
| `account.quickLinks` | own [quick links](../user-guide/browsing.md#quick-links) in the sidebar | Write | no | Administrators, Users |
| `account.recentFiles` | the dashboard's [Recent files](../user-guide/browsing.md#dashboard): the files one opened lately are recorded | Write | no | Administrators, Users |
| `account.homeFolder` | the sidebar's [Home](../user-guide/browsing.md#home-folder), and choosing one's home folder | Write | no | Administrators, Users |
| `account.favourites` | own [favourites](../user-guide/browsing.md#favourites-and-ratings) among the files, and the search `fav:` | Write | no | Administrators, Users |
| `account.playback` | remembering how far one played each video and audio file and read each PDF and book, to [resume](../user-guide/video-player.md#resume-and-watched-files) it and see what one watched or read; the search `watched:` (`read:`); the dashboard's **Continue** card | Write | no | Administrators, Users |
| `account.folderOrder` | keeping a folder listed in [an order of its own](../user-guide/browsing.md#an-order-per-folder) | Write | no | Administrators, Users |
| `account.tokens` | own personal access tokens, for programs calling the [API](api.md) as the account | Write | no | Administrators |
| `access.tokens` | the access tokens of the space's accounts: see and revoke them | Write | no | Administrators |
| `system.apiDocs` | the API documentation (`/api/docs`) | Read | no | Administrators |
| `connections.use` | see and open the connections to other storage one is allowed to use | Read | no | Administrators |
| `connections.own` | connect storage of one's own, private to the account | Write | no | Administrators |
| `connections.library` | the space's connections: make them, choose the groups that use them and the server's | Write | no | Administrators |
| `connections.server` | the server's connections, offered to spaces | Write | no | server administrators only |
| `server.settings`, `server.tenants`, `server.users` | the server's settings, spaces, every account | Write | no | server administrators only |
| `server.backup`, `server.streams` | backups, the list of video streams | Read | no | server administrators only |

**Server administrators** have every right in every space, plus the server's own. The file management rights
(`files.createFolders`, `files.createFiles`, `files.rename`, `files.move`, `files.copy`, `files.compress`,
`files.extract`, `files.upload`, `files.delete`, `files.deletePermanently`) are given to the Administrators group of
each space, and to no other group. Tick them for the other groups whose members may change the library's files.

Renaming a folder also needs the right everywhere below it: someone kept out of a sub-folder, or with it read-only,
can't rename or delete (nor later move) the folder holding it.

## Who decides

Three levels decide who gets what:

1. the **environment** can switch a right off for everyone, even administrators (`Sfe:Rights:Disabled`, e.g.
   `files.download` or `tracking.*`; `folder:write` switches off every right that changes files, `kind:write` every
   right that changes anything: a read-only server);
2. a server administrator can switch rights off in one **space** (Edit space › **Rights switched off in this space**;
   **Files read-only** and **Read-only** tick the rights that change files, or every right that changes something);
3. **groups** give the rest;
4. **folder rules** then say where: a group, or one account, may be kept out of a folder (Hidden), only use its files
   (Read only: the rights marked *Changes files* don't apply there) or have its rights in full
   ([Folder access](../administration/spaces-and-accounts.md#folder-access)).

Rights added by an upgrade are given once to the built-in groups of existing spaces (see [Upgrading](../upgrading.md)).
