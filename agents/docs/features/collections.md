# Collections (albums)

Code: server `src/Sfe.Core/Collections/` (`CollectionStore`, `CollectionItemWriter`, `CollectionReader`,
`CollectionPositions`, `CollectionLimits`, `CollectionRows`), entities `Data/Entities/Collections/`, model
`Data/CollectionModel.cs`; routes `src/Sfe.Api/Endpoints/Collections/` (`CollectionEndpoints`,
`CollectionItemEndpoints`, `CollectionAccess`); durability in `MissingFileRecorder`, `RelinkService`,
`DuplicateRemover`, `FavouriteCleanup`. Client `src/app/collections/` (`CollectionState`, `CollectionCommands`
eager; `CollectionEditor`, `CollectionHeadComponent`, `CollectionDrags`, `CollectionDialog`,
`CollectionLinksComponent` lazy), `styles/collections.css`; the listing's `?col=` route (`library-route.ts`,
`ListingPages.fetch`). Tests: `CollectionRouteTests`, `CollectionDurabilityTests`, `CollectionPositionTests`,
`collections/collections.spec.ts`, e2e `collections.spec.ts`. User docs: `docs/user-guide/collections.md`. Epic steps
A3.1 and A3.2 (2026-12), built from behaviour only.

Decided 2026-12-07 (A3.0): **own tables**, not a tag (a tag has no order, no cover, no owner).

## Data (each space's index database)

- `Collections`: `Id`, `Name` (≤ 200), `OwnerId` (accounts' id, no FK), `Shared`, `CoverFileId` (no FK: SQL Server
  refuses a second cascade path from `Files` to `CollectionItems`; a cover no longer among the items is ignored),
  `CreatedAt`, `UpdatedAt` (UTC). Indexes `OwnerId`, `Shared`.
- `CollectionItems`: key (`CollectionId`, `FileId`), `Position` (`long`); FKs to `Collections` and `Files`, both
  cascade; indexes (`CollectionId`, `Position`) for the pages and `FileId` for the cascade.
- `MissingFileCollectionItems`: key (`MissingFileId`, `CollectionId`), `Position`; FKs cascade to `MissingFiles` and
  `Collections`.
- Migration `Collections` (SQL Server and PostgreSQL); SQLite gets the tables at start (`DatabaseSchema`), tested by
  `CollectionRouteTests.AnUpdatedInstallGetsTheTablesAndTheRight`.

## Order

- **Positions are whole numbers spaced `2^24` apart** (`CollectionPositions.Place`): a block put between two items
  takes numbers in between (the gap split evenly), the others keep theirs; only when the gap runs out (about 24
  blocks put at one place) is the whole collection numbered again. Chosen over fractional strings: they sort the same
  on the three databases (no collation question: SQL Server's would be case-insensitive), one 8-byte column, and the
  cap makes a renumbering small. Before the first item: the first's position minus gaps (negatives are fine).
- Each change reads the collection's positions once (≤ `MaxItems` rows: bounded by the cap, not by the library) in a
  transaction, writes the rows that change, retries on `DbUpdateException` (two requests adding one file).
- Pages by key: `ORDER BY Position, FileId`, cursor `"{position}:{fileId}"`. No unique index on the position: a
  renumbering would collide in mid-statement on SQL Server; the file id breaks ties.

## Rules

- **Caps** (`CollectionLimits`): 10,000 files per collection, 500 collections per account per space, 1,000 files per
  change, pages of 100 (≤ 500), lists of 1,000 collections.
- **Who**: the owner sees and changes; anyone in the space (visitors too) **sees** a shared one; nobody else changes
  it (403 when seen, 404 when not: a private collection is never said to exist). Owners only, also for shared ones:
  a shared collection that others could change would need a history.
- **Each reader sees only their files**: the items' query joins `Files` filtered by the folder rules' SQL
  (`WhereVisible`, as searches and the Continue list), then `Seen` per item; counts use the same filter. The cover
  given is the chosen one if the reader sees it, else (one collection's routes) the first file it sees; the list
  gives only a chosen cover it sees.
- **Missing files behave as favourites**: a file that leaves the index with collection items is kept as missing
  (`MissingFileRecorder`, items in `MissingFileCollectionItems`), not shown nor counted meanwhile; a relink puts it
  back at its position (`CollectionRows.GiveAsync`, unless already there or the collection is full); forgetting the
  missing file drops them (cascade).
- **Deleted files leave** (cascade); the trash keeps no membership (a restored file is not put back). A duplicate
  removal gives the kept copy the removed copy's places. Renames and moves in SFE keep the index row, so the items.
- **Deleted accounts**: `FavouriteCleanup` deletes their collections (one statement per collection) and counts their
  owners in `AccountsAsync` (the start-time sweep).

## API and right

- Right **`collections.edit`** (since 24, area Tags, Members, Write, AtFolder Read, not guests). Reading needs
  `library.browse` only.
- `GET collections` (no counts: one count per collection would read every item), `POST collections`
  `{ name, shared?, paths? }` → 201, `GET|PUT|DELETE collections/{id}`, `PUT collections/{id}/cover` `{ path|null }`,
  `GET collections/{id}/items?after=&limit=` (a `SearchResults`, `total` on the first page),
  `POST collections/{id}/items` `{ paths, before? }` (indexes files not indexed yet, through `MarkTargets`),
  `POST collections/{id}/items/remove` `{ paths }`, `PUT collections/{id}/order` `{ paths, before? }` → 204.
- Adding needs the right at every file (`AllowsAll`, else 400 `paths`); removing and moving take only files the asker
  sees, others are ignored. `before` unknown: the end.
- A3.3: a collection is shared with people without an account as one public link (`Kind = Collection`, by its id),
  only by its owner, read at each visit as the owner sees it then; deleting the collection ends its links
  ([public-shares](public-shares.md), "Built (A3.3)"). The head's **Share…** opens the share dialog on it.

## Client

- The collection page is **the listing in a mode**: `?col=<id>` (`LibraryRoute.col`, alone in the address); its pages
  come from `api.collectionItems` and count as a search (`ListingStore.searching()` is true: no paste, upload or new
  folder into the top folder, items show their folder), no timeline, no sort box. The location section is replaced by
  `CollectionHeadComponent` (deferred) with the cover, name, count, who sees it and the owner's Rename / Share /
  Delete; the page title is the collection's name.
- Item menu: **Add to collection…** (`collection`, group organise; greyed out by folder rules; hidden for folders,
  connections, without the right, until the dialog is loaded); in the account's own collection **Move up**, **Move
  down**, **Use as cover**, **Remove from collection** (group `collection`). The four come from `CollectionEditor`,
  which the heading registers in `CollectionState.editor`: they are not in the first download.
- Selection bar: **Collection…** and **Remove from collection**. Drags (desktop): a listed file dropped on another goes
  before it (`CollectionDrags`, document listeners next to `ItemDrops`, which ignores files); a block moved to the
  end while more pages are to come is taken out locally and comes back with the last page.
- `CollectionDialog` (in `ListingDialogsComponent`): Add to collection (pick or name a new one), New collection,
  Rename, Delete. Sidebar section **Collections** (deferred), with **+** (New collection).
- First download +6.2 kB (941.9 → 948.1 kB): the commands' eager part, `CollectionState`, the API's routes, the route,
  the CSS.

## Decided against

- A search term `in:"name"`: not cheap. A search sorted by a collection's order needs a sort that exists only with
  that term (`SearchPages`, cursors, connections' `ISearchableFile`), and names are not unique (own and shared). The
  collection's page already lists it; a later step can add it.
