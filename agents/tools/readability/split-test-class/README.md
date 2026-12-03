# Test files split by subject (C# classes, client specs)

Files: `split_class.py` (a C# test class split), `verify.py` (its check), `sample-config.json` (the three kinds of
file a config writes); `split_spec.py` (a client spec split by its top-level `describe`s), `verify_spec.py` (its
check), `compare_vitest.py` (the tests of two Vitest runs compared). Python 3, no packages. Used for phase 7 of the
readability refactoring ([readability](../../../docs/development/readability.md); `ApiTests`, `TaggingTests`,
`AccessTests`, `SearchCombinationTests`, `ExploreRouteTests`, `admin-page.spec.ts`, `items.spec.ts`,
`access.spec.ts`, 2026-12-01).

## C# test classes

```sh
cp tests/Sfe.Tests/PublicApi/ApiTests.cs <tmp>/ApiTests.orig.cs                    # the copy the split reads
python agents/tools/readability/split-test-class/split_class.py <tmp>/ApiTests.orig.cs list
python agents/tools/readability/split-test-class/split_class.py <tmp>/ApiTests.orig.cs <tmp>/api.json tests/Sfe.Tests
dotnet format style Sfe.slnx --diagnostics IDE0005 --severity info --include <the new files>   # unused usings
python agents/tools/readability/split-test-class/verify.py <tmp>/ApiTests.orig.cs <the new files>
```

- `list` prints the members (`T` for a test, its lines, its name): the names a config places.
- The config names, for each file, its members (fixture fields, `TestContext`, set-up and clean-up, tests,
  helpers), its doc comment, attributes and declaration. A fixture member may go to several files; a test to one.
  The script refuses a member left out, a test placed twice, and overloads (several members of one name).
- The sample is a picture of the three kinds, not a config to run (its members come from two sources): the main
  file of a partial class (`keep_doc`, `[TestClass]`), a part of it (no attribute), a class of its own.
- **Class or partial.** A class of its own per subject when the fixture is small (the route tests' library,
  factory and client: each class has its own copy, as the other route test classes do). A partial class in files by
  subject when the fixture or its helpers are large and the tests use its fields (`_library`, `_services`): a base
  class could only offer them under PascalCase names (`.editorconfig` warns on visible fields with `_`), which
  would change the test bodies.
- A test reading files next to its source (`[CallerFilePath]`) stays in `tests/Sfe.Tests/`, not in a subfolder.
- Checks after a split: the sorted `dotnet test tests/Sfe.Tests --no-build --list-tests` (read with `grep -a`: the
  output holds bytes grep takes for binary) the same before and after, the full suite, the moved classes on Linux,
  and a grep of `agents/` and `docs/` for `<Class>.<Test>` names of tests that moved.

## Client specs

```sh
cp src/Sfe.Web/src/app/admin/admin-page.spec.ts <tmp>/admin.orig.ts
python agents/tools/readability/split-test-class/split_spec.py <tmp>/admin.orig.ts list
python agents/tools/readability/split-test-class/split_spec.py <tmp>/admin.orig.ts <tmp>/admin.json src/Sfe.Web/src/app/admin
cd src/Sfe.Web && npx prettier --write <the new files>        # name them: a glob rewrites other specs' line endings
npx tsc --noEmit --noUnusedLocals -p tsconfig.spec.json       # names left in a header that its file doesn't read
python agents/tools/readability/split-test-class/verify_spec.py <tmp>/admin.orig.ts <the new files>
node agents/tools/tests/run.mjs web                           # before and after, then:
python agents/tools/readability/split-test-class/compare_vitest.py <before>/web/vitest.json <after>/web/vitest.json
```

- The config: `{"files": [{"file": "x.spec.ts", "describes": ["X", "X on a narrow screen"], "drop": []}]}`;
  every top-level `describe` goes to one file, with the comments just above it.
- The header (imports, the file's `let`s, helpers, top-level `beforeEach` / `afterEach`) is copied into each file,
  without what that file doesn't read. The check is by name, outside strings, comments, `.name` and `name:`; a name
  it keeps by mistake (a word in a regular expression, a parameter of the same name) goes with `"drop": ["name"]`.
  A `let` written by a kept helper but read by no test of the file (`store` set by `setUp`) has to stay.
- The new files stay in the source's folder (their relative imports are the source's); name them after the
  component or service their `describe`s test.
- A shared module can't replace the copied header when the `describe`s assign the file's `let`s
  (`api = mockApi()`): an imported binding is read-only.
