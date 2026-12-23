# Search suggestions, filter panel and facet counts

Code: `src/Sfe.Core/Search/Suggestions/` (`SearchSuggestionService`, `SuggestedWord`, `SearchTermNames`,
`PrefixPredicates`), `Search/Facets/` (`SearchFacetService`, `SearchFacets`), `Api/Endpoints/Browsing/SearchAidEndpoints`,
rate limit `RequestLimits.Suggest`; client `library/topbar/search-box*` (`SearchBoxSuggestions`),
`library/search-filters/` (`search-suggest.ts`, `filter-query.ts`, `search-filters.dialog.*`), menu entry in
`folder-menu.ts`, styles `top-bar/search-filters.css`. Tests: `SearchSuggestionTests` (also on PostgreSQL),
`SearchAidRouteTests`, `search-box.component.spec.ts`, `filter-query.spec.ts`, `search-suggest.spec.ts`,
`search-filters.dialog.spec.ts`, e2e `search-filters.spec.ts`. Docs: `docs/user-guide/search.md#suggestions`,
`#filters-and-counts`. Epic step D1 (2026-12), built from SFE's own query language; no other project's code read.

## Suggestions (`GET api/v1/search/suggest?q=&path=`)

- Right `library.browse`, folder-scoped (404 for a `path` not seen); tags only with `tags.view`. Own fixed-window
  limit `suggest` (300 a minute per caller), apart from the searches' 240 so that typing never uses those up.
- `q` is one word (`SuggestedWord`: a lead `-`/`*` kept, a known term's name with its colon, the value unquoted; two
  words without a quote = nothing). A word alone: term names starting with it, tags (`t:` + name, by name, shorthand
  or alias, from `TagGraph` in memory, like every search), folders by name below `path` (never with a lead).
  After a term: its fixed values (`SearchTermNames`), tags, artists (`IX_Files_Artist`), extensions
  (`IX_Files_Extension`). **Cameras, albums, genres: not suggested** (no index; a `LIKE` on them would scan).
- At most 10 per kind; everything stops after 2 s (`Timeout`) and gives what it found (SQL Server reports the
  cancellation as a `DbException`: caught too).
- **Prefix queries** (`PrefixPredicates.StartsWith`): `LIKE 'x%'` on SQLite (the column is `NOCASE`: the LIKE
  optimisation seeks the index, checked by `APrefixIsSoughtOnTheColumnsIndexOnSqlite` with `EXPLAIN QUERY PLAN`) and
  SQL Server; on PostgreSQL a range `>= x AND < x + U+FFFF` under the column's ICU collation, then the `ILIKE` (as
  `InTree`). Distinct values are read **one seek per value** (`After`: the next value past the last): a `GROUP BY`
  would read every `.jpg` row before giving `.jpg`.
- Folder rules: `WhereVisible` on the files' and folders' paths; restricted users may get fewer than 10 (the seek
  skips hidden rows, bounded by the time limit).
- A new search term also goes into `SearchTermNames` (and its hint into `search-suggest.ts` `TERM_HINTS`).

## Facet counts (`GET api/v1/search/facets?q=&path=`)

- Same rights and scope as `GET search`, rate limit `search`. The search's own query (`FileSearchService.Matches`,
  folder rules, hidden tags, the account for `fav:`/`watched:`).
- Counts the matches first (`Take(10001)`), above `MaxFiles` (10,000) answers `tooMany` with nothing else read; then
  groups by extension (kinds derived in memory through `MediaClassifier`, so `type:` and the counts agree), by
  `TakenAt` year, by tag (set on the file, hidden tags left out). Top 10 each (kinds all four). 5 s limit →
  `timedOut`. Each count carries its `term` (`type:image`, `e:jpg`, `taken:2024`, `t:"Home made"`).
- No year modified: the query language has no term for the date modified (the panel's dates are "taken" only).

## Client

- The search box (eager) holds the list and the keys; `search-suggest.ts` (the request, the words of the hints,
  completing) is loaded by `import()` on the first keystroke. Suggestions come first in the listbox, the history
  after (ids `search-suggestions-<n>` across both); none highlighted at first so Enter still searches; Tab completes
  with the highlighted one or the first; a term's name keeps the caret after its colon and asks for its values.
  Requests: the existing 120 ms pause, the previous one aborted. Not in a connection's files (`route.c`).
- The filter panel is a `sfe-sheet` (`dialog.sheet.search-filters`) deferred in the search box (`@defer (on
  immediate)`, registers `Dialogs.searchFilters`): a side panel docked right above 760 px, the usual bottom sheet
  below. `filter-query.ts` reads only the forms it writes (`type:x`, `taken:a`, `a..b`, `>=a`, `<=b`, `s:>=`/`s:<=`,
  `r:hr|lr`, `w:>=`, `h:>=`, `d:>=`/`d:<=`, `t:`, `rating:>=N|none`, `fav:`, `watched:`/`read:`, `camera:`,
  `artist:`, `album:`, `genre:`, `year:`), each field once; everything else stays in `rest`, written first. A query
  with a top-level `,` is not read (the terms would go to the last group only).
- The search box has one options button (`.search-options-button`, icon `sliders`, 2026-12-23): a menu
  (`search-options.ts`) with **Filters…** (with "(N on)" and a badge on the button, `filtersIn`), **Explain this
  search** (checked while shown), **Save this search…** and **Search syntax**. It replaced four icon buttons; the box
  keeps the count and the scope chip at every width. The search's ⋯ menu still has **Filters…**.
- Bundle: +6.6 kB in the first download (4.2 kB of script: the list's template, keys, `SearchBoxSuggestions`, the
  icon; 2.4 kB of CSS); the panel and `search-suggest.ts` are lazy chunks.
- The panel's example values (`placeholder="10mb"`) carry `translate="no"`: they are query syntax, not words
  (`hard-coded-texts.spec.ts`).
