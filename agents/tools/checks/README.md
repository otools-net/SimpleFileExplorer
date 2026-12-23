# The workflows' checks, before a push

File: `run.mjs`. Runs here what the GitHub workflows `checks.yml` and `dependencies.yml` run on a push, with the same
commands from the same folders, and checks the texts' source file too (`i18n/extract.mjs --check`). Run it before
every push and every tag: a branch that skipped them once brought 331 commits to `edge` with formatting, lint, size,
build and advisory failures that all showed up at the same time (v2.1.0-rc.1, 2026-12-23).

```sh
node agents/tools/checks/run.mjs                        # every check (about 5 minutes)
node agents/tools/checks/run.mjs server client texts    # some groups; dependencies asks the registries online
```

| Group | Checks |
|---|---|
| `server` | `dotnet csharpier check .`; the Release build with `-warnaserror` (`--no-incremental`: an up-to-date build hides the warnings); `dotnet format style` and `analyzers` with `--verify-no-changes` |
| `client` | `npm run format:check`, `npm run lint` (in `src/Sfe.Web`); `readability/measure.mjs --check` |
| `texts` | `i18n/extract.mjs --check` |
| `dependencies` | `dotnet list package --vulnerable --include-transitive`; `npm audit --omit=dev` (web client) |

- Prints one line per check; a failed one gets the last 25 lines of its output and the path of its whole log (in
  the temp folder, `sfe-checks/<time>/`). Exit code 1 when one failed.
- It does not run the tests: `node agents/tools/tests/run.mjs` (and `quick` for the end-to-end quick set) does.
- Fixes: `dotnet csharpier format <files>`; `dotnet format style|analyzers Sfe.slnx --severity warn --include
  <files>`; `npx prettier --write <ts and css files>` (never the templates); sizes in
  [readability](../readability/README.md); advisories by updating the package, or pinning the transitive one in
  its project (`Sfe.Core.csproj`) or under `overrides` in `package.json`.
- The checks and the e2e quick set also run on GitHub for pushes to `edge`, `pre-release` and `feature/**`, and the
  quick set runs with ffmpeg (without it SFE makes no thumbnails, and the share specs wait for pictures).
