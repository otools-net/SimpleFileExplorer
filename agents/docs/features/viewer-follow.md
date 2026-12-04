# The viewer follows the file it shows

Code: `library/viewer/viewer-follow.ts` (`ViewerFollow`), `ListingStore.lastEdit` (set by `applyRenamed`,
`applyRemoved`), `ViewerComponent.renamed` / `resumeAt`. Tests: `viewer-follow.spec.ts`.

- `ListingStore.lastEdit` is the last rename or removal **this tab** applied (`ListingEdit`); the change feed's refresh
  (`ListingStore.refresh`) doesn't set it, it only replaces the items.
- Renamed here (name dialog, batch rename): the viewer shows the file again under its new path, opened as it was
  (as text, as an archive…); a video starts from where it was (`resumeAt` → the player's `startAt`, set after
  `show`, which resets it). Its elements are made again: the `@for` of the stage tracks the path.
- A rename made elsewhere reaches this tab as a refresh: the old path is gone, a new one is there, and nothing links
  them. It is treated as the file leaving.
- Gone from the listing (same `generation`: another listing is not "gone"): the viewer shows the file of the viewable
  list at the place it had (the next one; several deleted together are all skipped), else the one before, else it
  closes (owner's decision D4, 2026-12-03, as Windows Photos and Google Photos). A file not stepped through (opened
  as text, index -1) closes the viewer. Not past what is loaded: the last loaded file gone goes back, it doesn't
  load the next page.
- A toast says "… is no longer in this folder…" (the item menu's text) unless `lastEdit` names the path (removed
  here: the delete or move already said so).
- Edits made before the viewer opened are ignored (`handled` is set to the current `lastEdit` when it opens): an old
  rename from the path opened now doesn't move it.
