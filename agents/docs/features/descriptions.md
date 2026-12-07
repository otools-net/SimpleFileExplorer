# Descriptions of files

Code: server `src/Sfe.Core/Notes/` (`FileNoteService`, `FileNoteRows`, `FileNoteViews`, `FileNoteView`,
`FileNoteModels`), entities `Data/Entities/Notes/` (`FileNote`, `MissingFileNote`, `TrashNote`), model
`Data/FileNoteModel.cs`; search `Search/NoteFilter.cs`, `Search/SearchNoteTerms.cs`, `SearchQuery.OwnTerms.cs`; routes
`Api/Endpoints/FileNotes/` (`FileNoteEndpoints`, `FileNoteInput`), the `note` of `PropertyEndpoints.DescribeAsync`
(properties and details), `described` through `ListingMarks` → `AccountMarks` → `FileNoteService.AttachAsync`;
durability in `MissingFileRecorder`, `RelinkService`, `TrashIndex`, `DuplicateRemover`. Client `app/library/notes/`
(`FileNotes` service, `FileNoteComponent`, `ViewerNoteComponent`, `note-render.ts`, `note-texts.ts`),
`styles/notes.css`, `search-explain/search-desc.ts`, the search help's row. Tests: `FileNoteRouteTests`,
`FileNoteDurabilityTests`, `SearchCombinationTests.Notes` (+ the negation split in `.Terms`), `SearchSqlTests`,
`notes.spec.ts`, `search-desc.spec.ts`, e2e `descriptions.spec.ts`. User docs: `docs/user-guide/descriptions.md`
(scene `descriptions`), `browsing.md#details-panel`, `reference/search-syntax.md#descriptions`. Epic step A5.1
(2026-12), built from behaviour only.

## Data (each space's index database)

- `FileNotes`: key `FileId` (FK to `Files`, cascade: one per file), `Text` (≤ 10,000, `FileNote.MaxTextLength`),
  `AuthorId` (accounts' id, no FK, nullable), `UpdatedAt` (UTC, whole milliseconds: PostgreSQL keeps microseconds, so
  the `PUT` answer equals a later read).
- `MissingFileNotes` (key `MissingFileId`, cascade) and `TrashNotes` (`Id`, `TrashEntryId` cascade + index, `Path`
  inside the trashed item): the same three columns.
- Migration `FileNotes` (SQL Server and PostgreSQL); SQLite gets the tables at start (`DatabaseSchema`), tested by
  `FileNoteRouteTests.AnUpdatedInstallGetsTheTablesAndTheRight`.
- **One description per file, shared by the space** (not per account): who wrote it last and when are kept, not a
  history. The author's name is read from the accounts' database at each answer (`ShownNamesAsync`): renamed accounts
  show their new name, deleted ones none; visitors without an account get no name.
- Text kept as written but cleaned (`FileNoteService.Clean`): `\r\n` → `\n`, blank lines at the start and spaces at
  the end dropped (the first line's indentation stays: a code block). A text of spaces only deletes the row.

## Durability (decided 2026-12-07, A5.1)

- Renames and moves in SFE keep the index row, so the description.
- A file a scan no longer finds is kept as missing when it has a description (`MissingFileRecorder.HasWhatFollows`);
  a relink gives it to the target **unless the target has one** (`FileNoteRows.GiveAsync`, as ratings).
- **The trash keeps it** (`TrashNotes`), given back on restore to files without one meanwhile. Chosen over "deleted
  with the file": a delete undone from the trash should not lose a text someone typed. Deleted for good (permanent
  delete, trash emptied) → cascade.
- A duplicate removal gives the kept copy the removed copy's description **only when it has none** (a description
  written on the kept copy is a choice; joining two texts would make a third nobody wrote). The removed copy keeps
  its own in the trash entry.
- Not for connection files (`RemoteFile.Described`: only `desc:no` matches them).

## API and right

- `GET file-notes?path=` (`library.browse` at the file) → `{ path, text|null, author, updatedAt }`; 404 for a folder
  or a file not seen. `PUT file-notes` `{ path, text }` → the same; `text` missing → 400; over 10,000 → 400 `text`.
- Right **`files.describe`** (since **25**, area Tags, Members, Write, AtFolder Read, not guests). Revision 24 is held
  by `webhooks.manage` and `collections.edit` (parallel branches); 25 was the next free number. AtFolder Read: as tags
  and ratings, a description is the index's, not the disk's, so a Read folder rule still lets it be written.
- `note` on `GET files/properties` and `GET files/details` (null for folders and files without one): the details
  panel and the properties sheet need no second request.
- `described: true` on listed and found files (browse, search, timeline, collection items, continue, single-item
  answers): one query per page (`FileNotes` joined to the page's paths), for everyone, logged and skipped if the index
  can't be read.

## Search

- `desc:word`, `desc:"some words"` (LIKE `%text%`, case ignored as names are), `desc:yes` / `desc:no`; a quoted
  `desc:"yes"` is the word. Negatable through `SearchQuery.AddFilter` (`-desc:beach` also finds files without one).
  `desc:` empty is ignored (never a word).
- **Scale:** the predicate is a LEFT JOIN of `FileNotes` on the file's key (one row at most per file) with a LIKE that
  no index helps, the same cost class as a word in names. It is bounded by the search's own paging by key and the
  count's cap (`CountLimit`); the database can start from `FileNotes`, far smaller than `Files`. A full-text index
  is left for D3. The SQL baselines (`tests/samples/search-sql`) pin it.
- Client mirror `search-desc.ts` (wording, notes "A file has one description…" and "An excluded text also finds…").

## Client

- `FileNotes` (root): `canDescribe(item)` (right + `ListingStore.can` at the file, library only), `isDescribed`
  (this tab's copy first, else `item.described`), `known(path)`, `load`, `save`, `remember`: one map by path, so a
  text saved in the panel shows at once in the viewer strip and the properties.
- `FileNoteComponent` (`sfe-file-note`, `[item]`, `[initial]` from the answer around): rendered text, "Written by …
  on …", **Edit** / **Add a description** for writers; editing in a textarea (Ctrl+Enter saves, Esc cancels, keys
  stopped from reaching the listing and viewer), a length counter, **Remove** empties the text (saving then deletes).
  Used in the details panel (section **Description** after the details), the properties sheet, the viewer strip.
- `renderNote`: the Markdown viewer's `renderMarkdown` (no HTML, DOMPurify, `javascript:` refused) and then: heading
  ids removed, `#` links made text, every link in a new tab, **images of other sites stay placeholders for good**
  (`showExternalImages` is never called); library images show.
- Viewer: `ViewerNoteComponent` deferred in `viewer.component.html` after the stage, in a **third grid row** of
  `.viewer[open]` (`auto 1fr auto`): the stage shrinks, nothing covers the media; only for described files; folded to
  the first line (`noteFirstLine`) until opened, state in `sfe.viewer.note`. No "describe" entry in the viewer menu
  (`viewer.component.ts` is at 400 lines): phones write in **Properties** from the viewer's ⋮ menu.
- First download +0.8 kB (948.1 → 948.9 kB): the right id, models, API routes, the viewer's defer stub; markdown-it
  stays in the lazy chunks.

## Gotchas

- `PUT` answers must carry the stored time: `DateTime.UtcNow` with ticks failed `Assert.AreEqual(changed, read)` on
  PostgreSQL (microseconds); rounded to milliseconds.
- On a desktop e2e, clicking a file while another is selected selects it: clear the selection (Esc) before opening
  the viewer.
- `viewer-menu.spec.ts` "rename the picture shown" failed on android while other heavy runs (screenshots, other
  agents' suites) loaded the machine, and passed 5/5 alone, as on the base commit: the rename answer and the change
  feed's refresh race in `ViewerFollow` (a refresh first reads as the file leaving).
