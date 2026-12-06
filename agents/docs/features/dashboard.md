# Dashboard and start page

Code: client `src/app/dashboard/` (`dashboard-page.component.*`, `dashboard-widgets.ts` the registry,
`dashboard-layout.ts`, `dashboard-moves.ts` and `dashboard-layout-saves.ts` (Arrange), `start-page.ts` the guard,
`widgets/`), `styles/dashboard.css`; server the settings `Browse:StartPage` (`Options/Browsing/StartPage.cs`, user key
`browse.startPage`) and `Browse:Dashboard` (`browse.dashboard`), answered by `api/config` as `startPage` and
`dashboard`. Tests: `dashboard.spec.ts`, `dashboard-moves.spec.ts`, `DashboardLayoutTests`, e2e `dashboard.spec.ts`.
User docs: `docs/user-guide/browsing.md#dashboard`, `docs/administration/interface.md#browsing`.

- `dashboard` is a lazy route like the other pages: a header of its own (brand and **Files** to the library's top,
  the bell, Administration, Help; not the listing's top bar or ⋮ menu, whose entries act on the folder listed), then
  the cards. The ⋮ menu's **Dashboard** leads to it.
- **Registry** (`DASHBOARD_WIDGETS`): `id` (the name in layouts, never renamed), `title`, `icon`, `shown(can, config)`
  (the rights what it reads needs; `config` for what the server has, as `connections`), `load()` (a dynamic import: each widget its own chunk, nothing in the initial bundle).
  A widget is a component without inputs that reads what it shows itself (root services, `Api`).
- **Layout**: fixed columns (`DASHBOARD_COLUMNS` = 2), each a list of widget ids; `arrangeLayout` drops unknown ids
  (a layout saved by a later version), widgets not shown to the session and repeats, and puts extra columns at the
  end of the last. CSS grid: one column at ≤ 760 px, the columns one after the other.
- **Saved layouts** (`browse.dashboard`, a user key: the space's value is the administrators' default, each
  account's over it): text, ids by column, `,` between ids, `|` between columns (`parseLayout` / `formatLayout`);
  empty = `DEFAULT_LAYOUT`, `|` = no cards. The server only checks the characters (letters, digits, `,`, `|`;
  spaces dropped) and the length (1000): ids are the client's business, unknown ones skipped.
- **Arrange** (the pencil, for `account.preferences` with an account, or `settings.interface` with a space): a
  draft of the ids shown (`dashboard-moves.ts`: up / down, to the next column at the same height, remove, add to
  the shortest column); cards load when first shown (an added one too). Saving puts back the ids the session was
  not shown (`keepUnseen`: a right missing, connections off, a later version's widget) at their column's end.
  **Save** = `PATCH me/preferences`; **Save for the space** = `PATCH settings?level=tenant`, then the same value
  at the user level, which the server drops as equal to the inherited one (the administrator follows the space);
  **Use the space's layout** saves the inherited value of `GET me/preferences` (`keys[…].inherited`), dropping the
  row. Each reloads `api/config`. No unsaved-changes guard: Cancel or leaving drops the draft.
- Not in the settings pages (a text field would be no use): only the dashboard edits it; `docs/configuration.md`
  names the key.
- New widgets appear in `DEFAULT_LAYOUT` only: an account or space that saved a layout gets them from **Add a card**.
- **Start page** (`browse.startPage`: `dashboard` default since 2.0, `home`, `root`): the guard `startPage` on the
  `''` route acts only on the app's **first navigation**, to the address **without a query**, from a **fresh
  history entry** (`history.state` without the router's `navigationId`, read when the module loads): a bookmark, a
  typed address, a new tab. A reload, back from another site, `?path=…` and every in-app `/` (the brand, the root
  crumb) keep the listing. Old clients and servers without `startPage`: `root`.
- The guard loads the configuration (it needs the user's setting) and hands it to the listing page
  (`takeStartConfig`) so the start costs one `api/config`; `home` also loads the home folder (`HomeFolderService`),
  and opens the top of the library when there is none or it is not there. Everything injected **before** the first
  `await` (the injection context ends there).
- Widgets so far (`widgets/`, specs in `widgets/widgets.spec.ts`):
  - `files` (`library.browse`): the folder Files opens: `api/browse` of the top (first page, 13 items: folders
    come first), then of `access.start` when the server names one (folder rules leading one way down, as
    `ListingStore.start`). Its first 12 folders and the counts (`directoryCount`, `fileCount`). Spec
    `widgets/files-widget.spec.ts`.
  - `places`: home folder and quick links; a file's link opens it in its folder (`reveal(path, null, true)`, as
    `recent`).
  - `searches` (`account.quickLinks` and `library.browse`): the saved searches of the quick links, each with its
    match count (`SearchCounts`, a minute's cache); spec `widgets/saved-searches-widget.spec.ts`
    ([quick-links](quick-links.md#saved-searches-search-links-21)).
  - `onThisDay` (`library.browse`): the pictures taken on today's month and day in earlier years, by year
    ([timeline](timeline.md#on-this-day-b41)).
  - `continue` (`account.playback`): the videos, audio files, PDFs and books the account started and didn't finish,
    latest first, 12 (`GET me/playback/continue`, [watched-and-resume](watched-and-resume.md#continue-dashboard));
    spec `widgets/continue-widget.spec.ts`.
  - `recent` (`account.recentFiles`): [recent files](recent-files.md), the latest 10.
  - `notifications` (`library.browse`): the latest 5 of `Notifications`, read only (the header's bell acts on them);
    reading them marks nothing read.
  - `tags` (`tags.view`): `searched` and `viewed` of `SidebarService` (`api/tags/sidebar`, reloaded on open); a tag
    navigates to `?q=t:"…"`.
  - `storage`: `api/storage` for the library's top, read once.
  - `uploads` (`files.upload`): `UploadQueue.batches`, after `resume()` (the interrupted ones, once per page). A
    batch links to its folder (`browseParams(target, connection)`), whose operations panel acts on it: no buttons
    on the card.
  - `connections` (`connections.use` and `config.connections`): `UsableConnections.load(true)`, each linking to
    `?c=`, its state words (sign in again, read only, read and change).
  - Administrators' widgets (spec `widgets/admin-widgets.spec.ts`), each shown with the right of the route it reads:
    - `scan` (`index.scan` and `library.browse`, the route's): `api/scan`, the space's scan running or the last
      one since the server started (`describeScan` for the counts); read again every `SCAN_POLL_MS` while it runs and
      the page shows. Its folder opens the listing (the scan panel cancels).
    - `tasks` (`tasks.view`): `api/tasks` once; the tasks running (progress, `detail`), then those whose
      `lastRun` failed or was interrupted, a run linking to `admin?section=tasks&page=history&run=`.
    - `keepAlive` (`settings.keepAlive`): `api/keep-alive` once; mode, folders with an `error`, the last ping;
      links to Keep alive › Status.
- e2e: `global-setup.ts` sets the e2e library's start page to `root` (the specs opening `./` expect the listing);
  `dashboard.spec.ts` opens `./dashboard`; its Arrange test cancels, never saves (the devices run at once as one
  account). The docs-screenshots `library` scene opens `?path=` for the same reason;
  scene `dashboard` takes `dashboard.png`, `phone-dashboard.png` and `dashboard-arrange.png` (cancelled).

## Testing gotcha

- The dashboard page spec waits until no card shows a spinner: a new widget whose route the spec's `mockApi`
  doesn't answer keeps spinning (unanswered mocks never resolve): mock it in `setUp`.
