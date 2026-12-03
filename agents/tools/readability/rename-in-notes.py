"""Rewrites the paths of files renamed in the index (`git add` done) in the agents' notes.

    python -X utf8 agents/tools/readability/rename-in-notes.py

Reads `git diff --cached -M --name-status`, then in every tracked `.md` under `agents/` and `AGENTS.md` replaces
each old path by its new one: the full path (`src/Sfe.Core/Files/Compression/ZipWriter.cs`), the path without
`src/Sfe.Core/` or `src/Sfe.Api/` (`Files/Compression/ZipWriter.cs`, `Core/Files/…`), each with or without `.cs`;
for the client, the path from `src/app/`, `app/` or the app's folder (`core/api/api.service.ts`), with or without
`.ts`. Prints the notes it changed. Line lengths are not rewrapped.
"""

import re
import subprocess

renames = [
    line.split("\t")[1:]
    for line in subprocess.run(
        ["git", "diff", "--cached", "-M", "--name-status"], capture_output=True, text=True, check=True
    ).stdout.splitlines()
    if line.startswith("R")
]


def forms(old, new):
    """The ways a note names a file: full path, then shorter ones; with `.cs`, then without."""
    pairs = [(old, new)]
    for root, short in (("src/Sfe.Core/", ["Sfe.Core/", "Core/", ""]), ("src/Sfe.Api/", ["Sfe.Api/", "Api/", ""])):
        if old.startswith(root) and new.startswith(root):
            pairs += [(s + old[len(root):], s + new[len(root):]) for s in short]
    app = "src/Sfe.Web/src/app/"
    if old.startswith(app) and new.startswith(app):
        pairs += [(s + old[len(app):], s + new[len(app):]) for s in ("src/app/", "app/", "")]
    with_ext = [(o, n) for o, n in pairs]
    without = [(o[:-3], n[:-3]) for o, n in pairs if o[-3:] in (".cs", ".ts") and n[-3:] == o[-3:]]
    return with_ext + without


notes = [
    f
    for f in subprocess.run(["git", "ls-files", "agents", "AGENTS.md"], capture_output=True, text=True).stdout.split()
    if f.endswith(".md")
]
for note in notes:
    try:
        with open(note, encoding="utf-8", newline="") as file:
            text = file.read()
    except UnicodeDecodeError:
        continue
    changed = text
    for old, new in renames:
        for o, n in forms(old, new):
            # Not inside a longer path or name: no path character before or after.
            changed = re.sub(r"(?<![\w/.])" + re.escape(o) + r"(?![\w/])", n, changed)
    if changed != text:
        with open(note, "w", encoding="utf-8", newline="") as file:
            file.write(changed)
        print(note)
