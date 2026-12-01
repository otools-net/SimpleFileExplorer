# Test classes split by subject (C#)

Files: `split_class.py` (the split), `verify.py` (the check), `sample-config.json` (the three kinds of file a
config writes). Python 3, no packages. Used for phase 7 of the
[readability plan](../../../docs/development/readability-refactoring-plan.md) (`ApiTests`, `TaggingTests`,
`AccessTests`, `SearchCombinationTests`, 2026-12-01).

```sh
cp tests/Sfe.Tests/ApiTests.cs <tmp>/ApiTests.orig.cs                    # the copy the split reads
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
