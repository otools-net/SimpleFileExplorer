# Versioning and changelog

Files: `Directory.Build.props` (`<Version>`), `CHANGELOG.md`, `changelog/<major>.x.md`. How the version is read at
run time: [app-version.md](../architecture/app-version.md).

## Branches

- **`edge`**: all work is committed there until it is ready (decided 2026-10-19). Its pushes build nothing on GitHub
  (`docker-image.yml` runs on pushes to `main` and tags only); no version bump there.
- **`main`**: gets `edge` when the user says it is ready, with the version bump in the merge (or a commit right
  before it on `edge`, then fast-forwarded). Never commit work directly on `main`.

## Versioning

`<Version>` is semantic `major.minor.patch`, with a pre-release part only for a pre-release (below); the build
scripts accept nothing else. It changes **only when `edge` is
merged into `main`**, once for everything merged, from the `## Unreleased` section of `CHANGELOG.md`:

- only `### Fixed` → bump patch: `1.0.0` → `1.0.1`;
- any `### Added` / `### Changed` → bump minor, reset patch: `1.0.1` → `1.1.0`;
- major only when the user asks (2.0.0: the release-2.0 plan); nothing to merge in the changelog (docs, tests, build scripts, `AGENTS.md`,
  `agents/` only) → no bump.

**Pre-releases** (`2.0.0-rc.1`, when the user wants one before a major): `<Version>` and the tag say it
(`v2.0.0-rc.1`; the workflow refuses a tag differing from `Directory.Build.props`), the image gets only its own tag
(never `latest` nor `2.0`), nuget.org never takes it, and the changelog names it like a version (`## 2.0.0-rc.1`,
from `## Unreleased`). The release after it adds its own section (`## 2.0.0`) with what changed since, the
pre-release's section kept: `SemanticVersion` orders them (`rc.9` < `rc.10` < the release), so the update page shows
an install on 1.x both, and one on the pre-release only what came after.

**Before every push and tag**, `node agents/tools/checks/run.mjs` passes: it runs what the workflows `checks.yml`
and `dependencies.yml` run ([checks tool](../../tools/checks/README.md)). v2.1.0-rc.1 was tagged after 331 commits made
on `pre-release`, where no workflow ran, and failed all three workflows at once; they now run on `pre-release` and
`feature/**` too.

**Before a version bump or a tag**, the whole .NET suite passes on Linux in WSL too (owner's rule, 2026-11-30: CI
runs on Linux, and 1.87.0 failed there with two tests passing on Windows): [linux-tests](../../tools/linux-tests/README.md)
without `SFE_TEST_FILTER`, a long run, so in the background with its progress reported
([long-runs](../environment/long-runs.md)). A failure there is fixed before the bump, not after the tag.

## Releasing (the Docker image)

- A pushed tag `v<Version>` publishes `ghcr.io/otools-net/sfe:<Version>`, `:<major>.<minor>` and `:latest`
  (`.github/workflows/docker-image.yml`; it refuses a tag differing from `Directory.Build.props`). Tag the commit that
  bumps the version: `git tag v1.80.0`, `git push origin v1.80.0`, only when the user asks (it publishes).
- The same tag builds the portable packages (jobs `appimage` on Linux, `windows` on a Windows runner, each with its
  smoke test) and publishes the GitHub release `v<Version>` with them and `SHA256SUMS.txt` (job `release`); its notes
  are the `## <Version>` section of `CHANGELOG.md` (missing = the job fails), a `-` in the version makes a pre-release.
  "Run workflow" builds the packages as run artifacts only. The job downloads only `SFE-*` and the client package
  (`Otools.Net.Sfe.Client.*`, after the job `nuget`): the whole run's artifacts include the image's build record
  (`*.dockerbuild`), whose download failed v2.0.0's first release (2026-12-04). A re-run of a failed job uses the
  workflow of the tagged commit: a fix to the workflow needs the tag moved. Packages: [portable-build](../environment/portable-build.md).
- Each push to `main` publishes the image `:edge` (the last merge, not released yet); the `edge` branch publishes
  nothing. Details: [docker.md](../environment/docker.md), `.github/workflows/docker-image.yml`.

## Changelog

- Each commit on `edge` with a user-visible change adds its lines under `## Unreleased` at the top of `CHANGELOG.md`
  (created when missing): `### Added` / `### Changed` / `### Fixed`, one short user-facing line per item. A change
  that breaks something for existing installs or programs (a major version only) goes in `### Breaking`, the first
  section, saying what to do about it (the update page shows any section title). Not for
  docs, tests or build scripts alone.
- Keep items short (two or three lines): what the user gets and the setting or route to look for; how it works goes
  in `docs/`. The 1.86.0 section alone was 400 lines, a third of the file.
- **One file per major version**: `CHANGELOG.md` holds `## Unreleased` and the versions of the newest major;
  each earlier major is in `changelog/<major>.x.md` (1.x: 1.33.0 to 1.87.0; moved there 2026-11-26 before 2.0.0,
  so 1.87.0 was written there directly).
  When the next major starts, move the previous major's sections into its own file and add it to the
  `## Earlier versions` list at the end of `CHANGELOG.md`. Links in those files start with `../`.
  `TheChangelogFilesHoldOneMajorVersionEach` checks no version is in the wrong file.
- The merge into `main` renames `## Unreleased` to `## x.y.z` (the new version). The parser skips headings that aren't
  versions, so the update page never shows `Unreleased` and `TheShippedChangelogHasTheRunningVersion` holds on `edge` too.
- All the files are embedded in Sfe.Api (`changelog\*.md` as `changelog/<name>`; the Dockerfile copies the folder)
  and read together by `MigrationEndpoints.LoadChangelog`, so an install upgrading from 1.x still sees each version
  it skips. `TheShippedChangelogHasTheRunningVersion` checks the newest version of all files is the running one and
  no version is in two files; items may use `` `code` `` and `**bold**` only.
- What an upgrade does to an install stays in `docs/upgrading.md`.
