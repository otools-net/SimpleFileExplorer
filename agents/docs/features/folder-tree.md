# Folder tree

Code: server `Core/Library/LibraryBrowser.Folders.cs` (`SubFolders`, `HoldsFolders`), `FolderNames.cs`,
`IndexedSubFolders.cs`, `SubFolderAsk.cs`, `SubFolderModels.cs`, `Api/Endpoints/Browsing/FolderTreeEndpoints.cs`
(`GET api/v1/browse/folders`); client `app/library/folder-tree/` (`FolderTree` service, `folder-tree-rows.ts`,
`FolderTreeComponent`, `FolderTreePaneComponent`, `FolderTreeSheetDialog`, `TREE_KEYS`, `folder-tree-keys.ts`),
`library/location/tree-button.component.ts`, `styles/folder-tree.css`, drops in `files/commands/item-drops.ts`.
Tests: `FolderTreeRouteTests`, `FolderAccessRouteTests.TheFolderTreeShowsOnlyWhatTheSubjectSees`,
`folder-tree-rows.spec.ts`, `folder-tree.component.spec.ts`, e2e `folder-tree.spec.ts`. User docs:
`docs/user-guide/browsing.md#folder-tree`, `keyboard.md#folder-tree` (images `folder-tree.png`,
`phone-folder-tree.png`: scene `folderTree`). Epic 2026-12 E1; behaviour of Explorer/Finder's sidebar trees only.

## Endpoint (E1.1)

- `GET browse/folders?path=&after=&limit=` (`library.browse`, `FolderScoped`): the folder's sub-folders only, `{ path,
  items: [{ name, path, hasChildren }], total, next }`; `next` is passed as `after`. Default 200, max 500
  (`MaxSubFolderPage`). 404 as `browse` (`BrowseEndpoints.FolderListing`, now internal).
- Order: always by name (`FolderNames.Order`: `NaturalComparer`, then ordinal so two names never tie: Linux may hold
  `a` and `A`), whatever the listing's sort, as Explorer's tree. Keyset: a binary search for `after`.
- The names are read once per folder (`FileSystemEnumerable`, directories only, hidden items by the setting, the work
  folder left out at the root) and kept while its last write time is the same (32 folders, LRU, apart from the
  listing's 8); `LibraryBrowser.Forget` drops them with the listing's cache (SFE's changes).
- Folder rules: the parent's `ListingFilter` (hidden names out; a path-only folder lists only its way, by iterating the
  filter's few names, never the whole folder), `total` counts what is left. Cost per page: the page plus the filter's
  names.
- **`hasChildren`:** a look at each folder of the page, at most `PeekEntries` (64) entries each and `PeekBudget`
  (4096) for the page; a folder found → true, the enumeration ended → false, else null. The folder's own filter
  applies, from the rules alone (`state.Access.At(child)`, no disk read per child as `FolderChecks.At` does). Folders
  left null ask the index in one query (`IndexedSubFolders`: `Directories` by full path, `Any` child by `ParentId`):
  known → its answer, not indexed (never scanned, excluded) → null. The index failing is logged, the page answered.
  The client draws null as a folder that may open; opening it says.

## Client (E1.2)

- `FolderTree` (root, imported only by lazy code): `nodes`, `children` (`LoadedChildren`: paths, total, next,
  loading, failed), `expanded`; `rows` flattens it depth first (`treeRows`), with a `more` line after a folder's
  loaded pages. One read per folder at a time (`reads`: a second ask awaits the first; `expand` of a folder whose
  read runs waits for it, else `reveal` found nothing while the root's first page was still coming).
- Open folders are kept per space in `localStorage` (`sfe.folderTree.open.<space id>`, last 300); an open folder whose
  children weren't read reads them (an `effect` on `rows`). A failed read (not 404) stays marked `failed`: no read
  loop while the server is down; opening it again retries. A 404 closes it.
- `reveal(path)`: opens every folder above and reads its parent's pages until it is there (`REVEAL_PAGES` = 10 pages
  of 200); further down a parent of 2,000+ folders, the folder listed isn't shown (its parent is).
- Freshness: `ChangeFeed.listen(…, { own: true })` (new option: this tab's changes too, which `listen` leaves out)
  → after 400 ms, a folder whose children were read is read again (as many as loaded, up to 1000); one not read gets
  `hasChildren: null` (its arrow shows).
- `FolderTreeComponent`: virtual scrolling by hand (fixed row height, 28 px; 40 in the sheet; `OVERSCAN` 8), its own
  scroller (`max-height: min(50vh, 440px)`); a `more` line in view reads the next page. Links are real `href`s
  (`libraryParams`: always the library, also while a connection is listed), a plain click navigates through the
  router, Ctrl/middle clicks open tabs; a folder the session only passes through (`passesThrough`) opens in the tree
  instead. Context menu: `FolderMenu.linkTarget` (none while a connection is listed: its entries use `browseParams`).
- Where: the sidebar's **Folders** section (`section[sfeFolderTree]`, after the connections), in `@defer (on
  immediate)`: the tree, its CSS (`styleUrl` + `ViewEncapsulation.None`, as the palette) and its service are a chunk
  of their own. Foldable by its heading (`sfe.folderTree.folded`). Not drawn when `SidebarService.narrowScreen` (≤ 760
  px, the sidebar a drawer): `button[sfeTreeButton]` (first in the location head, shown ≤ 760 px by `location.css`)
  opens `FolderTreeSheetDialog` (`dialogs.folderTree`, in `ListingDialogsComponent`), whose tree is made when it
  opens and which closes when a folder is picked.
- First download: +1.15 kB raw (952.76 → 953.91 kB; the section's defer trigger, the tree button, the sprite's
  `folder-tree` icon, `ChangeFeed`'s option, `location.css`), gzip ±0.
- Keys: `TREE_KEYS` (↑ ↓ → ← Home End Enter, no modifier), handled on the tree's `keydown` (`treeKeyAction`, pure),
  which stops their propagation so the page's handler never sees them; the page's other keys (Backspace, `[`, `]`,
  Delete…) still work there. The sheet lists a **Folder tree** group (`SheetArea` `tree`, from `sfe-folder-tree` in
  the DOM, hidden behind the viewer); `keyboard-docs.spec` writes its table. Roving tab index on the `a[role=treeitem]`.
- Not covered: connections' folders (the tree is the library's; a connection's own tree would need its provider's
  listing per node), dragging a folder *from* the tree (no `data-path` on its rows: the quick links' `dragstart` would
  take the place listed, a connection's).

## Drops (E1.3)

- Rows carry `data-drop` (the folder) and `data-drop-library`: `ItemDrops` treats them as the listing's folders (move,
  Ctrl = copy, `FileTransfers.transfer`: the same gains check and dialogs), but the place they stand for is the
  library (`placeOf`), and files from the computer dropped on one upload into the library. Permission for a folder not
  listed: the space's rights (`transfers.allows`); the server checks the folder's.
- Phones: no drag (touch screens cancel drags); **Move to…** of the selection bar or item menu, as before.
