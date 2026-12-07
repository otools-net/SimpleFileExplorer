# Rights

Code: `src/Sfe.Core/Access/RightSets/RightCatalog.cs` (+ `Rights` ids), `RightsEvaluator.cs`, `AccessService.cs`;
`src/Sfe.Api/Security/` (`RequireRight`, policy provider, `CurrentAccess`); client `core/rights.ts`,
`core/config.service.ts` (`can`/`canAny`). User docs: `docs/reference/` (rights).

## Adding a right (rules)

- Every route names its right(s): `.RequireRight(Rights.X)` (any of several), or `.AllowAnonymous()` for the
  session/setup routes (a route checking a token itself adds `RightMetadata` too). `AccessTests.EveryRouteNamesARight`
  fails otherwise.
- A new function gets a right in `RightCatalog` (scope, `GuestAllowed` = false for anything that changes something or
  tells about the server, default groups, `Kind` and `AtFolder`: [right-kinds.md](right-kinds.md)), the same id in the
  client's `core/rights.ts`, and the client hides what needs it (`config.can(...)`, `AdminSubpage.rights`).
- A right added after 1.34 gets `since: RightCatalog.Revision + 1` (`RightDefinition.Since`):
  `AccessService.GrantNewRightsAsync` (Program.cs, each start) gives it once to the built-in groups of existing spaces
  by `DefaultGroups`, tracked by `Tenants.RightsRevision` (null = 0); new spaces get `Revision`. Without it, existing
  installs never get the right.
- Giving an existing right to more built-in groups: add them to its defaults and raise its `since` to the new
  revision (the file management rights went to Administrators at 28, `LibraryRights.AdministratorsChangeFiles`).
  The grant can't tell "never had it" from "taken away", so each existing space gets it once in **every** default
  group: fine for groups new to it, but a group that had it before and lost it by hand gets it back.
- A right taken away after its revision stays away (`RightsRevision` is past it); a space- or server-wide switch-off
  (`TenantDisabledRights`, **Files read-only**, `Sfe:Rights:Disabled`) wins over any grant.
- File management rights (`files.createFolders` … `files.compress`, `Area` "File management"): Administrators only by
  default (owner, 2026-12-07); before 28 no group had them.

## How rights are evaluated

- `RightsEvaluator.GetAsync(new AccessSubject(tenant, user))`: server administrators everything; others the union of
  their groups' rights in the library; a visitor without an account the Guests group's when the library has
  `GuestAccess` (and `Sfe:Security:AnonymousGuests`); minus the library's `TenantDisabledRights`, minus guest-forbidden
  rights for guests (anonymous or `UserKind.Guest`), minus `Sfe:Rights:Disabled` (applied at each read; ids,
  `prefix*`, `kind:write`, `folder:write`).
- Per folder: folder rules narrow where the rights apply ([folder-access.md](folder-access.md)); in the client,
  `ListingStore.can(right, item?)` for what depends on the folder, `config.can` for the rest.
- A library membership is a group in it.
- `CurrentAccess` picks the library: the cookie's if the account still reaches it, else its first; for visitors the
  `sfe.guest` cookie's if open to guests, else the first library. With an access token: the token's library, or
  `X-SFE-Tenant` among those the account reaches; rights = the account's ∩ the token's list
  ([access-tokens](access-tokens.md)).
- Settings rights by prefix: [settings-new-key.md](settings-new-key.md). Space administrators: [accounts.md](accounts.md).

## Testing a new right

- A right added for existing installs: its update test sets `RightsRevision` to the one before and the installed
  version **below** the current one (with the same version: "No update is due").
- Provider-neutral upgrade test (SQLite and PostgreSQL): downgrade through EF from the factory's
  `IDbContextFactory<AccessDbContext>` instead of SQLite SQL (`AdministratorFileRightTests`).
