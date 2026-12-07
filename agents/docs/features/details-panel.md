# Details panel (E2)

Code: server `Api/Endpoints/Browsing/FileDetailsEndpoints.cs` (+ `FileDetailsContracts`, `FileDetailsServices`),
`PropertyEndpoints.DescribeAsync` (shared with `GET files/properties`), `Core/Access/Sharing/PublicShareCounts`,
`PreviousVersions.CountAsync`, `PhotoPropertyReads.IndexedAsync`; client `library/details/` (`DetailsPanel` service,
`DetailsFrameComponent` (eager), `DetailsPanelComponent`, `DetailsTagsComponent`, `DetailsResizeDirective`,
`details-texts.ts`), the ⓘ button in `topbar.component.html`, `LISTING_KEYS.details`, styles
`details-panel.css` (lazy) and the frame in `tag-sidebar.css`. Tests: `FileDetailsRouteTests`,
`details-panel.spec.ts`, `files.spec.ts` (keys), e2e `details-panel.spec.ts`. Docs:
`docs/user-guide/browsing.md#details-panel` (screenshot `details-panel.png`, scene `details`), `keyboard.md`,
`managing-files.md#properties`. Epic steps E2.1, E2.2 (2026-12), built from the behaviour of Finder's inspector,
Explorer's details pane and photo apps' info panels; no code read.

## Server: `GET api/v1/files/details?path=`

- Right `library.browse` at the item (as the properties); 404 for what the caller doesn't see. The answer is
  `GET files/properties`'s (`item` with tags, rating, the asker's favourite, `takenAt`; `details`; `canChecksum`;
  `access`) plus:
  - `versions`: a file's previous versions, for whoever has `files.view` at it (null for folders and otherwise).
    `CountAsync` reads only the `Path` of every `PreviousVersion` trash row and compares as `ListAsync` does (no
    index on the path: fine while the trash is purged), not capped at 100.
  - `shares`: the caller's own public shares whose target is **this very path**, neither ended nor expired; null
    without `files.share` there, for the library's top, and for visitors. Shares of chosen items (`Items`) are not
    counted. Reads the caller's rows of the space (few), paths compared with `LibraryPaths.PathComparer`.
  - `photo`: the index's columns (`PhotoProperties.Of(row)`, `fromFile: false`) of a picture or video once
    `DetailsVersion` is set; null otherwise. The file is never read here: the panel then asks
    `GET files/properties/photo` (rate limit `media`) for lens, exposure, title and keywords.
- No rate limit: the client asks once the selection settles (150 ms) and aborts the previous request.
- Not in the C# facade's areas (`/files/details` is no prefix of `/files/properties`): left to the raw client.

## Client

- `DetailsPanel` (root, eager, tiny): `open` (`sfe.details` = `open`), `width` (`sfe.details.width`, 240–560 px, 320 at
  first), `available` = not `narrowScreen` (`max-width: 999px`, its own query: the sidebar's 760 px would give the panel
  to phones in landscape, 800 px wide), `shown`. `sfe-details-frame` (eager, host `display: contents`, so the page keeps
  8 dependencies) renders the `<aside class="details-panel">` frame with its width at once and the content in `@defer
  (on immediate)` with an empty placeholder: no layout jump when the chunk arrives. The frame is a flex sibling of
  `main.page` in `.layout`, sticky under the top bar like the sidebar; its child scrolls, so the resize edge (absolute
  on the frame) stays put.
- Keys: `LISTING_KEYS.details` = **I** or **Alt+Enter** (was `properties`, Alt+Enter only): toggles the panel where it
  is available, else opens the properties sheet as before (phones). The viewer keeps Alt+Enter for Properties (its own
  binding now). The item menu's Properties entry lost its "Alt+Enter" shortcut text in the listing.
- Target (`DetailsPanelComponent.target`): several selected → a summary from the listed items (no request);
  one → its details; none → the folder listed (`route.path`), or for a search / connection a short text (with the
  results count). A connection's file shows what the listing has (no request: the route is library-only).
- The heart and stars are `sfe-viewer-marks` with `[withKeys]="false"` (hints without the viewer's keys); the tags
  are `sfe-details-tags` (chips with ×, `sfe-tag-picker`), changed through `changeFileTags` and
  `ListingStore.applyFileTags`; both read the **listing's** item, so changes made elsewhere show at once.
- `sfe-photo-details` got an `initial` input: the index's values show while the file is read ("Reading the rest of
  the details from the file…"); a failed read keeps them.
- The selection bar's dock moves its `right` by the panel's width (`SelectionBarComponent` host binding), so the bar
  stays centred over the listing.
- A file's description: section **Description** (`sfe-file-note`, its `initial` from the answer's `note`), shown
  when the file has one or the session may write one, written in place ([descriptions](descriptions.md), A5.1).
- A folder's totals are asked only on **Count** (they count the whole tree in the index).
- Phones and screens under 1000 px: no panel and no button; the properties sheet stays.

## Gotchas

- Never run `npx prettier --write` on a folder of the client: it rewrites the HTML templates of other components
  (they aren't Prettier-formatted) and turns CRLF files to LF; format only the files you changed.
- The inline templates of the page and the top bar went over 40 lines: both moved to `.html` files.
