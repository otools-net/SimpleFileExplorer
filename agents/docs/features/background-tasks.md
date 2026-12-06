# Background tasks, history and run logs

Code: `src/Sfe.Core/Tasks/` (`BackgroundTasks`, `TaskHistory`, `TaskRunLog`, `TaskLogProvider`), entities in
`Data/Entities/Tasks/`; client `src/app/tasks/` (`TasksSection`: Tasks/Schedules/History, `TaskHistory`, `tasks.ts`
wording). Schedules: [schedules.md](schedules.md).

- `BackgroundTasks` describes/starts/cancels scan, trickplay pass, similar videos and thumbnails (thumbnails: cancel
  only, `ThumbnailService.CancelAll`).
- Each run of the first three is a `TaskRuns` row written at start (`TaskHistory.Begin`) and completed at the end with
  outcome, summary and log JSON; rows still `Running` at start-up become `Interrupted` (`RecoverAsync`); purge after
  `Tasks:LogRetentionDays`.
- Logs: `TaskLogProvider` (an `ILoggerProvider`, filter `Sfe` ≥ Debug) copies entries of the async flow whose
  `AsyncLocal` `Begin` set — call `Begin` from the run's own method (an awaited async method restores the caller's
  value on return); tasks/threads it starts inherit it. Long logs keep the first and last 1000 lines.
- `Transfer` runs (one per transfer job, [connections](connections.md)) are only in the history: `BackgroundTasks.
  IsListed` keeps them out of the list, start and cancel routes (404), `CanSchedule` out of schedules.
- A new job: give it a trigger + `Begin`/`CompleteAsync` and a case in `BackgroundTasks`.
- A run begun with `TaskTrigger.Manual` keeps who started it (in memory, `TaskStarter`); its end goes to
  `TaskEndings`, told by the change feed as a notification
  ([notifications.md](notifications.md#task-runs-that-ended-step-45b)). The history opens on one run with
  `admin?section=tasks&page=history&run=<id>` (`TaskHistoryComponent.show(id)`).
- Bodyless start routes take inputs from the query (`POST api/tasks/{task}/start?path=`,
  [api-routes.md](../development/api-routes.md)).
- `PhotoDetails` (2026-12, "Read photo details"): starts by itself when files are due
  ([photo-details](photo-details.md#the-task-read-photo-details-backgroundtaskkindphotodetails)).
- `MusicTags` (2026-12, "Read music tags"): the same for audio files, 3 minutes after a space starts
  ([music-tags](music-tags.md#scans-and-the-task-read-music-tags-backgroundtaskkindmusictags)).
- `ConnectionIndex` (2026-11-15): one run per connection synced (`ConnectionIndexes`, `ConnectionIndexJob`); Path =
  the connection's name, null for an account's own; Run now / schedules sync every connection the library indexes
  ([connection-index](connection-index.md#sync-connectionindexer)).
