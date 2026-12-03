# Rewriting existing texts: what changes with them

Read `SKILL.md` first: it says how to rewrite. This file lists what else in the repository depends on a text, and
the checks to run. The commands run from the repository's root.

## Size of a change

- Rewrite one area per commit: one page of `docs/`, or the texts of one screen (one settings file, one dialog).
- A rewrite changes wording only. A wrong fact found on the way is fixed in a commit of its own, so that a reviewer
  of the rewrite can trust that the meaning is the same.
- Add a line under `## Unreleased` in `CHANGELOG.md` that names the area ("Scanning settings: hints and help reworded
  to read more easily").

## A page of `docs/`

- **Headings stay as they are** unless a heading itself is unclear. Other pages and the app's help link to headings
  by their anchor (`page.md#heading-text`), and the app's "?" buttons open them (`ADMIN_HELP`,
  `agents/docs/features/help.md`). When a heading must change, change every link to it.
- Links, images, the names of buttons and pages in bold, and code (`keys`, routes, commands) stay exactly as they
  are.
- Lines stay within 120 characters, like the rest of the page.
- Check the links and anchors:

  ```sh
  node agents/tools/docs-screenshots/check-links.mjs
  ```

## Texts of the client (`src/Sfe.Web/src/app/`)

- **Translation ids.** The id of a text is a hash of its wording, so a rewritten text gets a new id. Write the
  source file again and commit it with the texts:

  ```sh
  node agents/tools/i18n/extract.mjs
  node agents/tools/i18n/extract.mjs --check
  ```

- **Hints** stay within 200 characters (`settings.spec.ts` checks it). A hint is one complete sentence that says what
  the setting does; the rest goes in `help`. A hint with no `help` field may get one.
- **Tests find elements by their text.** Search the old wording in `src/Sfe.Web/src/**/*.spec.ts` and in
  `tests/e2e/`, and update what you find in the same commit. Then run the client's tests:

  ```sh
  node agents/tools/tests/run.mjs web
  ```

  A text that phones show (a dialog, a menu, a toast) also runs the end-to-end quick set
  (`node agents/tools/tests/run.mjs quick`).
- **Screenshots show texts.** Regenerate the screenshots of the screen whose texts changed
  (`agents/docs/environment/docs-screenshots.md`), once the wording is settled.
- **The docs quote texts.** Search the old wording in `docs/` too: pages quote hints, toasts and refusals.

## Texts of the server (`src/Sfe.Api/`, `src/Sfe.Core/`)

- A problem's `detail` and a right's name can be rewritten. A problem's `type` word and a right's key never change:
  programs depend on them (`agents/docs/development/api-versioning.md`).
- Tests compare some of these texts: search the old wording in `tests/` and update it. Run the tests of the classes
  you touched (`node agents/tools/tests/run.mjs dotnet -- --filter …`).

## Measuring

```sh
node agents/tools/texts/find-hard-sentences.mjs docs/administration/my-account.md   # one file, each sentence listed
node agents/tools/texts/find-hard-sentences.mjs                                    # every file, counts only
```

The count of an area should fall after a rewrite. A count of zero is not the goal: some listed sentences are fine,
and some hard sentences are not listed.

## Optional: a reader who has not seen the text

Only when the owner asks for it (subagents are a last resort in this project). Give a new agent only the rewritten
text and one line describing the reader. Ask it to say in its own words what each paragraph tells the reader to do
or to expect, and to list the sentences that it had to read twice. Compare its answers with what the text means.
