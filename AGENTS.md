# AGENTS.md

Guidance for AI agents working on this repository. This file is the only one read at the start of a session: the basic
rules, then where the notes of each area are (`agents/docs/`, read when the work needs them). `README.md` is the short
overview for users, `docs/` the end-user documentation; building, testing and the code are described in
`agents/docs/`.

**SFE — Simple File Explorer**: self-hosted web file explorer for a home media library (browse, preview
photo/video/audio, index, search, tag, find duplicates and similar videos), with accounts, rights and several libraries.
.NET 10 minimal APIs + EF Core (SQL Server, SQLite and PostgreSQL) in `src/Sfe.Core` / `src/Sfe.Api`, Angular client in
`src/Sfe.Web`, tests in `tests/Sfe.Tests`. **It is in production**: every change keeps existing installs working.

## Keeping these notes current

- Add what the next agent would need (a convention, a gotcha, a command that works or fails), fix or delete what is
  wrong. One fact per bullet, short.
- Details go in `agents/docs/<area>/<topic>.md`, **one small file per functionality**: prefer a new file over growing
  one that already covers several things. Each file starts with its title and the code files it is about.
- This file stays short (it is loaded in every session): rules that hold for any work, never implementation details
  nor a list of notes. A new note gets one line in its area's index, `agents/docs/<area>/README.md` (what it covers,
  where the code is): "Covers" is one short phrase and "Code" at most three names, the note holds the rest.
- **Read only what the work needs:** the index of the area, then the notes whose line matches. Plans, handovers and
  security audits are read only when the work is about them.
- Areas: `architecture/` (how the app is put together), `development/` (rules for changing it), `environment/`
  (commands, build, this machine), `features/` (one file per function of the app).
- Link between notes with relative links; `node agents/tools/docs-screenshots/check-links.mjs` checks them.
- A plan (`agents/docs/development/*-plan.md`) is removed once its epic is finalized: move what stays true (decisions,
  gotchas, how it works) into the feature notes, then delete the plan, its line in the area's index and every link
  to it (`check-links.mjs` finds them). Git history keeps it; work still left becomes a new, smaller plan or a bullet.

## Basic rules (details in the linked notes)

- **Production:** a change to the database, stored files, caches or settings ships with its tested migration path
  ([production-upgrades](agents/docs/development/production-upgrades.md)); both DB providers must work
  ([database](agents/docs/development/database.md)).
- **Version + changelog:** each commit on `edge` adds its lines under `## Unreleased` in `CHANGELOG.md`; the version
  is bumped only when `edge` is merged into `main` (patch for fixes only, minor for a feature); none for
  docs/tests/build only ([versioning-and-changelog](agents/docs/development/versioning-and-changelog.md)).
- **Before a push or a tag:** `node agents/tools/checks/run.mjs` passes (the workflows' format, lint, size, build and
  advisory checks, on any branch) ([checks tool](agents/tools/checks/README.md)).
- **Tests** come with every feature and fix; not done until `dotnet test` and `npm test` pass
  ([testing](agents/docs/development/testing.md)); run them with `node agents/tools/tests/run.mjs [dotnet|web|e2e]`,
  which names the failed tests on the first run (never `dotnet test | tail`) ([tests tool](agents/tools/tests/README.md));
  a new or changed .NET test also runs on Linux in WSL, and the whole .NET suite does before a version bump or tag
  (CI is Linux) ([linux-tests](agents/tools/linux-tests/README.md));
  a change seen on phones also runs the end-to-end quick set and its area's specs, a phone bug fix adds one
  ([testing-e2e](agents/docs/development/testing-e2e.md)).
- **Clean output:** after a build or test run, `src/Sfe.Api/wwwroot` holds only the current build's files
  (`npm run build` cleans it by itself: [build](agents/docs/environment/build.md)).
- **Sample files:** media and documents that tests and tools use (png, mp3, mp4, swf, epub…) are committed in
  `tests/samples/` and copied, never made per run; a new sample, or a change to what makes one, updates them in the
  same commit with `agents/tools/samples/update-samples.mjs` ([test-samples](agents/docs/development/test-samples.md)).
- **User docs:** user-visible changes go in `docs/` with screenshots ([user-docs](agents/docs/development/user-docs.md)).
- **User texts:** every text a user reads (docs, hints, help, dialogs, toasts, error details) is written and
  rewritten with the `user-texts` skill: complete, natural sentences ([ui-texts](agents/docs/development/ui-texts.md)).
- **Rights:** every route names its right; new functions get one ([rights](agents/docs/features/rights.md)).
- **Scale:** millions of files; nothing proportional to a folder or the index per request
  ([scale](agents/docs/development/scale.md)).
- **Fully local:** no external URL in the client ([fully-local](agents/docs/development/fully-local.md)).
- **Licence (MIT):** never copy from GPL/AGPL or unlicensed projects; a feature seen there is rebuilt clean-room from
  its behaviour; no GPL/AGPL dependency ([clean-room](agents/docs/development/clean-room.md)).
- **Git:** work is committed on the `edge` branch, merged into `main` when ready; messages `claude: <short summary>`;
  commit only when asked ([versioning-and-changelog](agents/docs/development/versioning-and-changelog.md)).
- **Readable code:** new and changed code keeps the size limits and rules of
  [readability](agents/docs/development/readability.md) (120-character lines, 60-line functions, one type per file…);
  a refactoring changes no behaviour and is committed apart from features and fixes.
- **Long runs:** a command expected to take more than 10 minutes runs in the background with a cron task reporting
  its progress every 30 minutes, deleted when it ends ([long-runs](agents/docs/environment/long-runs.md)).
- **This machine:** read `agents/local-machine-rules.md` first (specs, where temp files go, local paths); create it
  if missing, and add to it whatever you learn about this machine's environment. It is gitignored: anything true on
  any machine goes in the committed notes ([dev-machine](agents/docs/environment/dev-machine.md)).
- **Agent tools:** put any reusable helper (scripts, drivers, generators) in `agents/tools/<job>/` with a `README.md`,
  never only in the scratchpad; work output goes to a temp folder, not the repo.

## Where the notes are

Nothing below is read at the start of a session. Read the index of the area the work is in, then only the notes whose
line matches the work; plans, handovers and security audits only when the work is about them.

| Area | Index | Holds |
|---|---|---|
| Architecture | [agents/docs/architecture/](agents/docs/architecture/README.md) | how the app is put together; [source-layout](agents/docs/architecture/source-layout.md) says what each folder holds |
| Development rules | [agents/docs/development/](agents/docs/development/README.md) | rules for changing the app (database, API, tests, texts, security), plans and audits |
| Environment | [agents/docs/environment/](agents/docs/environment/README.md) | commands, build, running the app, this machine |
| Features | [agents/docs/features/](agents/docs/features/README.md) | one note per function of the app, with where its code is |
