# An order per folder

Code: server `Core/Access/PersonalPlaces/FolderOrderService.cs`, entity `Data/Entities/Access/FolderOrder.cs`
(`FolderOrders`, access database), `Api/Endpoints/MyAccount/FolderOrderEndpoints.cs` (`api/me/folder-order`), the
browse route (`BrowseEndpoints.BrowseAsync`, `folderOrder=true`), `AccountPathMoves.MoveFolderOrdersAsync`; client
`library/folder-order/folder-order.service.ts`, `ListingStore.folderOrder` / `sort` / `descending`,
`library-route.ts` (`folderOrderOf`), the sort button's menu (`location/sort-menu.ts`, `SortMenu`: fields, direction,
**Keep for this folder** with a bookmark on the button while kept) and the folder menu's `keepOrder`. Tests:
`FolderOrderTests`, `folder-order.spec.ts` (client and e2e). User docs: `docs/user-guide/browsing.md#an-order-per-folder`.

- Decisions D10–D12 (2026-12-03): kept with the account on the server (follows to other devices and through renames),
  no inheritance by subfolders, the view (grid / list) not kept per folder.
- **Rule**: in a folder that keeps an order, that order wins over the one the address carries (`sort=`, `desc=`), even
  an address typed or shared with `sort=`: the folder is listed in the account's own order. The other folders use the
  address's, which travels from folder to folder as before (`ListingStore.linkParams`).
- The server reports the account's order on every browse answer (`DirectoryListing.folderOrder`, even when not asked)
  and applies it only with `folderOrder=true` (older clients and API users unchanged). The client asks when it has
  the right `account.folderOrder` (Members, not guests, `since: 19`). Searches and connection folders keep none.
- The client's `sort()` / `descending()` are the folder's own when it keeps one, so next pages, refreshes, added items
  and the location bar follow it. While kept, the sort menu's fields and directions change the folder's order
  (`FolderOrderService.change`, then a reload), not the address.
- Rows: one per (account, space, folder) as the host compares paths; read by account and compared in memory (SQLite's
  `lower` knows ASCII only). Values that aren't a folder order (written by another version) read as by name; `PUT`
  refuses them (400). A folder not seen: 404.
- Renames and moves in SFE: `PathMoves` (step "folder orders") moves the rows at or below the folder. Deleting a
  folder leaves its row (harmless; it comes back if the folder does).
