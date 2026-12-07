# Background tasks

**Administration › Background tasks** gathers the jobs the server runs on its own. It refreshes while shown; its first
line says what runs now and what runs next. Rights: `tasks.view` (Tasks, History), `tasks.run` (Run now, Cancel),
`tasks.schedule` (Schedules).

## Tasks

![Background tasks › Tasks](../images/admin-tasks-tasks.png)

The index scan, trickplay, similar videos, the trash purge and thumbnails, each with its state, progress, last run and **next run**: the
exact time, how long until then, and why (which schedule, or trickplay's own periodic check).

- **Run now** starts a task (a scan covers the folder browsed last and asks first).
- **Cancel** stops it: a scan keeps what it already indexed; trickplay stops its pass and forgets the videos waiting
  until its next check; a comparison keeps the previous result; thumbnails being rendered are dropped and asked for
  again by the listings.
- **Schedule** opens a new schedule for that task.
- Thumbnails can't be started or scheduled: listings ask for them.
- **Connection index** brings the space's index of each [connection](connections.md#the-index-of-a-connection)
  opened in it up to date with the storage's files; **Run now** and schedules sync every one of them, one after the
  other. It also runs by itself when a connection is opened, and with **Sync now** on the connection.
- **Trash purge** deletes for good what has been in the [trash](file-management.md#trash) longer than the space's
  **Days in the trash**. It also runs by itself when the trash is used (at most twice a day).
- **Read photo details** reads the date taken, the camera, the place and the other details that photos and videos
  hold in their metadata (EXIF, XMP, IPTC, or a video's QuickTime tags), for the files that were indexed before SFE
  read these details. Scans read them for every new or changed file, so the task is needed mostly after an update.
  It starts by itself about two minutes after a space starts, when some files are left to read. It reads one file at
  a time, and only the start of each file. If you cancel it, the next run goes on from where it stopped.
- **Read music tags** reads the title, the artist, the album and the other tags of the audio files that were indexed
  before SFE read these tags ([Music tags](../user-guide/video-player.md#music-tags)). Scans read them for every new
  or changed file, so the task is needed mostly after an update. It starts by itself about three minutes after a
  space starts, when some files are left to read. It reads one file at a time, and only its tags. If you cancel it,
  the next run goes on from where it stopped.
- **Picture fingerprints** makes the fingerprint of each picture that **Similar pictures** compares
  ([Duplicates & moves](duplicates-and-moves.md#similar-pictures)). It makes the fingerprint from the picture's
  thumbnail, and it makes the thumbnail first when the picture has none. It starts by itself about two minutes after a
  space starts and after each scan, when some pictures have no fingerprint yet. If you cancel it, the next run goes on
  from where it stopped. It needs thumbnails to be turned on and ffmpeg.
- **Similar pictures** compares the fingerprints of the pictures, as **Compare now** does on the
  [Similar pictures](duplicates-and-moves.md#similar-pictures) page.

## Schedules

![Background tasks › Schedules](../images/schedule-form.png)

Start a scan (of a folder or the whole library), a trickplay check, a similar-video comparison, a trash purge, a
connection index sync, a reading of photo details, or a [sync job](#sync-jobs) (scheduled from the job: **Schedule**):

| Runs | |
|---|---|
| **Once** | At a date and time |
| **Repeatedly** | Every N minutes, hours or days from a start |
| **Every day** | At a time |
| **On some days of the week** | At a time |

- While you fill in a schedule, the next five runs are shown as the server works them out.
- Each schedule shows its next and last run, and can be turned off without deleting it (the checkbox), edited or
  deleted.
- Times are shown in your browser's time zone; daily and weekly times follow the server's clock (the page says so when
  the two differ).
- A run that comes due while the task already runs is recorded as *skipped* (a trickplay check is queued after the
  current one instead); runs missed while the server was off are not caught up.

## History

![Background tasks › History, with a run's log open](../images/task-run-log.png)

Every run of a scan, trickplay check or comparison: when, how long, what started it (by hand, a schedule, automatic),
how it ended (completed, cancelled, failed, interrupted by a server stop, skipped) and a summary.
Transfers between places and runs of sync jobs (task **Sync job**, named after the job; a dry run says so in its
summary) are listed here too.

- The list can be filtered by task.
- Click a run for its log, live while it runs (the first and last 1,000 lines of a long one are kept).
- **Clear history** deletes the finished runs.
- Whoever started a run by hand is told when it ends, and those with `tasks.view` when a run fails, in the
  [notifications](../user-guide/browsing.md#notifications); their **Open** button leads here, on that run
  (`admin?section=tasks&page=history&run=<id>`).

## Sync jobs

![Background tasks › Sync jobs](../images/admin-sync-jobs.png)

A sync job copies a folder's new and changed files to another folder: in the library or in a
[connection](connections.md), on either side. Right `sync.manage` (Administrators), with `files.copy` (and
`connections.use` for a connection). Jobs run when you start them, or by their [schedules](#schedules).

- **New sync job** opens the job's sheet: its **Name**, the **Folder to copy** and the folder it is **Copied into**
  (**Change…** opens the places and their folders: the folder opened is the one chosen), and what a run does:
  - **Copy the changes**: files missing at the target are copied, files changed at the source since the job wrote
    them are replaced (the old one to the target's trash). Nothing is deleted.
  - **Mirror**: as copying, then what the source no longer has is deleted at the target (to its trash), after the
    whole source was read. **Delete at most** a share of the target (50 % when empty, counted from 10 files on) or a
    number of files: a run that would delete more deletes nothing and says so in its result.
- **Leave out**: name patterns, one per line, left out at both sides (`*` any characters, `?` one, `**` any
  folders; with a `/`, a path from the job's folders, e.g. `Raw/**`).
- **Replace and delete for good**: a target connection without a trash (WebDAV, SFTP, FTP…) needs it ticked.
- A file changed at the target since the job wrote it is left alone and counted as changed at the target. A file
  already the same at the target (size, and content hash when both places give one) is taken as the job's.
- Each job shows its folders, mode and last result, or its run going on, with:
  - **Run**: a run in the background (**Stop** ends it after the file it writes).
  - **Dry run**: the same walk writing nothing; its list opens when it ends. **Last dry run** shows the list again:
    what a run would copy, replace, delete or leave alone (**Show more** reads the next lines).
  - **Run and delete**, after a mirror's deletes were held by its limits: runs again, deleting past them (asked first).
  - **Schedule**: the schedule form opens under the job (once, repeatedly, every day or on some days, as other
    [schedules](#schedules)); it needs `tasks.schedule` too. A scheduled job shows its **Next run** and a link to the
    **Schedules**, where its schedules are changed, turned off or deleted.

    ![A job's schedule form](../images/sync-job-schedule.png)

  - **Change** (changing the folders forgets what the job wrote: the next run compares the files again) and
    **Delete** (the files it copied stay, its schedules go with it).
- A schedule runs the job with the rights of the account that saved it (its owner), as if they pressed **Run**:
  copies, no dry run, deletes held by the limits stay held. When it can't start (the owner's account is gone or may
  no longer, a connection needs signing in again, a folder is gone), the run is in the history as failed, saying why.
- Runs are in the [History](#history) (task **Sync job**). A run that ends is told in the
  [notifications](../user-guide/browsing.md#notifications) of whoever started it; a failed one, scheduled or not,
  to everyone who sees the tasks.

![A sync job's sheet](../images/sync-job-editor.png)

## Webhooks

A webhook is an address that SFE calls with a short, signed JSON message when files are added to the space, when a
scan or a sync of a connection ends, or when a background task fails. Other programs, such as Home Assistant, ntfy or
n8n, can then act on it. This page lists the space's webhooks. You can make a new one, send it a test message, see
its last messages, change it, give it a new secret or delete it. It needs the right `webhooks.manage`
(Administrators). How the messages look, how to check their signature, and examples for some receivers are on the
page [Webhooks](webhooks.md).

## Settings

![Background tasks › Settings](../images/admin-tasks-settings.png)

**Keep runs and logs for (days)** (`Sfe:Tasks:LogRetentionDays`, default 30, 0 = until cleared; a server setting;
**Keep for…** on the History page leads here). Schedules and runs are stored in the database (tables `TaskSchedules`
and `TaskRuns`).
