# Development rules: index of the notes

`agents/docs/development/`: rules for changing the app. One line per note: open a note only when the work touches what
it covers. A new note gets its line here ([AGENTS.md](../../../AGENTS.md), "Keeping these notes current").

| Note | Covers | Code |
|---|---|---|
| [production-upgrades](production-upgrades.md) | migration paths, upgrade steps | `MigrationCoordinator`, `Core/Upgrades/Steps/` |
| [versioning-and-changelog](versioning-and-changelog.md) | version bumps, `CHANGELOG.md`, git | `Directory.Build.props` |
| [database](database.md) | migrations, schema, what differs per provider | `Core/Data/`, `ModelDialect` |
| [postgres](postgres.md) | PostgreSQL: collations, `LIKE`, the suite on it | `src/Sfe.Core.Postgres/`, `agents/tools/postgres-check/` |
| [scale](scale.md) | paging, batches, snapshots | |
| [paths](paths.md) | root-relative paths, case | `Core/Paths/LibraryPaths` |
| [api-routes](api-routes.md) | minimal API conventions and gotchas | `Sfe.Api/Endpoints/` |
| [api-versioning](api-versioning.md) | `/api/v1`, breaking changes, OpenAPI baseline | `ApiRoutes`, `ProblemTypes`, `OpenApiBaselineTests` |
| [code-style](code-style.md) | C# style | `.editorconfig` |
| [readability](readability.md) | size limits, names, comments, checking tools | `agents/tools/readability/` |
| [namespaces](namespaces.md) | `Otools.Net.Sfe.*` namespaces, old log-level keys | `LegacyLogCategories` |
| [bundle-size](bundle-size.md) | the client's initial download: budget, what is lazy | `angular.json`, `agents/tools/bundle-size/` |
| [frontend](frontend.md) | Angular conventions, CSS, icons, phone sheets | `src/Sfe.Web/src/` |
| [fully-local](fully-local.md) | no external resources | `ApiTests` |
| [clean-room](clean-room.md) | features seen elsewhere: licences, clean-room rule, dependencies | `LICENSE` |
| [security](security.md) | security rules, first audit, attack vectors to test | `Sfe.Api/Security/` |
| [file-operations](file-operations.md) | rules for changing library files | `FolderRuleService.BeginMoveAsync` |
| [ui-texts](ui-texts.md) | texts users read: UK English, tone, glossary | `.claude/skills/user-texts/`, `agents/tools/texts/` |
| [translations](translations.md) | texts marked for translation, ICU plurals, extraction | `core/i18n/`, `src/locale/`, `agents/tools/i18n/` |
| [user-docs](user-docs.md) | what goes in `docs/`, README, OpenAPI | `docs/` |
| [testing](testing.md) | test rules and helpers | `tests/Sfe.Tests/Infrastructure/`, `src/testing/` |
| [testing-backend](testing-backend.md) | SQLite pool, ffmpeg tests, junctions | `tests/Sfe.Tests/` |
| [testing-client](testing-client.md) | Vitest/jsdom gotchas | `src/testing/setup.ts` |
| [testing-e2e](testing-e2e.md) | Playwright on phone-sized devices, gotchas | `tests/e2e/` |
| [test-samples](test-samples.md) | committed sample files, keeping them up to date | `tests/samples/`, `agents/tools/samples/` |

## Plans, handovers and audits

Read one only when the work is about it (continuing the plan, a security change that touches a finding): they
are long and say nothing a feature or fix needs. A finished plan is deleted ([AGENTS.md](../../../AGENTS.md)).

| Note | Covers | Code |
|---|---|---|
| [after-2.0-plan](after-2.0-plan.md) | open points left by release 2.0, its lasting decisions | |
| [media-tools-plan](media-tools-plan.md) | plan: audio player, viewer's item menu, picture editor, order per folder | `app/player/`, `app/library/viewer/`, `app/editor/` |
| [feature-research-2026-12](feature-research-2026-12.md) | research: similar apps compared, feature ideas and their cost | |
| [feature-epic-2026-12](feature-epic-2026-12/README.md) | plan: the research's features in steps with checklists, quick wins first | |
| [security-audit-2026-11](security-audit-2026-11.md) | second audit: findings A1–A13 and their status | `Sfe.Api/Security/`, `LibraryPaths`, `Ffmpeg` |
| [security-audit-2026-12](security-audit-2026-12.md) | third audit (open internet): B1–B14, going-online checklist | `LocalVisitor`, `SecurityHeaders`, `OutboundPolicy` |
