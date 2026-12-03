"""Splits one client spec file into several, moving its top-level `describe` blocks as they are.

usage: python split_spec.py <source.spec.ts> list                    # the top-level blocks: name, lines
       python split_spec.py <source.spec.ts> <config.json> [<dir>]   # writes the files (default: the source's folder)

Run it on a copy of the source kept outside the folder written to. The config (see sample-spec-config.json):

    {"files": [{"file": "x.spec.ts", "describes": ["XComponent", "XComponent on a narrow screen"]}]}

- What comes before the first `describe` (imports, the file's `let`s, helper functions, `afterEach`) is the
  header: each new file gets a copy of it, without the imported names and the declarations it does not use
  (checked by name, again until nothing more goes). `beforeEach` / `afterEach` at the top always stay.
- A name the check keeps by mistake (a parameter or a word of the same name elsewhere) is left out with
  `"drop": ["url"]` in the file's entry: `npx tsc --noEmit --noUnusedLocals -p tsconfig.spec.json` names them.
- Every top-level `describe` goes to exactly one file, with the comments just above it, in the source's order.
- Then `npx prettier --write` on the new files (imports that got shorter) and `npm test`.
"""

import json
import os
import re
import sys

STATEMENT = re.compile(r"^(import|export|let|const|var|function|async function|type|interface|class|enum|beforeEach|"
                       r"afterEach|beforeAll|afterAll|vi\.|/\*\*|/\*|//)")
DESCRIBE = re.compile(r"^describe(\.\w+)?\((['\"`])(.*?)\2")


def read(path):
    with open(path, encoding="utf-8-sig", newline="") as f:
        text = f.read()
    newline = "\r\n" if "\r\n" in text else "\n"
    return text.replace("\r\n", "\n").split("\n"), newline


def top_level_blocks(lines):
    """Blocks starting at column 0: a comment starts a block that the next statement joins."""
    blocks, current, comment_only = [], [], False
    for line in lines:
        starts = line != "" and STATEMENT.match(line) is not None
        is_comment = line.startswith(("/**", "/*", "//"))
        if starts and current and not comment_only:
            blocks.append(current)
            current = []
        if starts:
            comment_only = is_comment and (not current or comment_only)
        current.append(line)
        if comment_only and not is_comment and not line.startswith((" *", " */")) and line != "":
            comment_only = False
    if current:
        blocks.append(current)
    return blocks


def parse(lines):
    """(header blocks, describes as {name, lines})."""
    first = next(i for i, l in enumerate(lines) if DESCRIBE.match(l))
    while first > 0 and lines[first - 1].startswith(("//", "/*", " *")):
        first -= 1
    header = top_level_blocks(lines[:first])
    describes, current = [], None
    pending = []
    for line in lines[first:]:
        if current is None:
            if line == "":
                continue
            if not DESCRIBE.match(line):
                assert line.startswith(("//", "/*", " *")), f"code between describes: {line!r}"
                pending.append(line)
                continue
            current = {"name": DESCRIBE.match(line).group(3), "lines": pending + [line]}
            pending = []
            continue
        current["lines"].append(line)
        if line.startswith("});"):
            describes.append(current)
            current = None
    assert current is None and not pending, "the last describe is not closed at column 0"
    return header, describes


def declared_names(block):
    text = "\n".join(l for l in block if not l.startswith(("//", "/*", " *")))
    if text.startswith("import"):
        return None
    found = re.match(r"(?:export )?(?:async )?(?:let|const|var|function\*?|type|interface|class|enum)\s+(\w+)", text)
    return [found.group(1)] if found else []


QUOTED = re.compile(r"'(?:[^'\\\n]|\\.)*'|\"(?:[^\"\\\n]|\\.)*\"")
COMMENT = re.compile(r"//[^\n]*|/\*.*?\*/", re.S)


def code_only(text):
    """The text without its quoted strings and comments (template literals stay: they hold code)."""
    return COMMENT.sub("", QUOTED.sub("''", text))


def used(name, texts):
    """Whether `name` is read in one of `texts`: not as a property (`.name`), an object key (`name:`), in a
    string or a comment."""
    pattern = re.compile(r"(?<![\w.$])" + re.escape(name) + r"\b(?!\s*:(?!:))")
    return any(pattern.search(code_only(t)) for t in texts)


def prune_import(block, rest, drop=()):
    text = "\n".join(block)
    braces = re.search(r"\{([^}]*)\}", text)
    if not braces:
        default = re.match(r"import\s+(?:type\s+)?(\w+)\s+from", text)
        return block if not default or used(default.group(1), rest) else []
    names = [n.strip() for n in braces.group(1).replace("\n", " ").split(",") if n.strip()]
    local = [n.split(" as ")[-1].replace("type ", "").strip() for n in names]
    kept = [n for n, name in zip(names, local) if name not in drop and used(name, rest)]
    if not kept:
        return []
    if len(kept) == len(names):
        return block
    return [text[: braces.start()] + "{ " + ", ".join(kept) + " }" + text[braces.end():]]


def pruned_header(header, body, drop=()):
    blocks = [[] if (declared_names(b) or [None])[0] in drop else list(b) for b in header]
    changed = True
    while changed:
        changed = False
        for i, block in enumerate(blocks):
            if not block:
                continue
            others = ["\n".join(b) for j, b in enumerate(blocks) if j != i] + [body]
            names = declared_names(block)
            if names is None:
                new = prune_import(block, others, drop)
                if new != block:
                    blocks[i], changed = new, True
            elif names and not used(names[0], others):
                blocks[i], changed = [], True
    kept = []
    for original, block in zip(header, blocks):
        if block:
            kept.append(block)
        elif kept and original[-1] == "" and kept[-1][-1] != "":
            kept[-1] = kept[-1] + [""]  # the blank line after a block left out
    return kept


def file_text(header, describes, drop=()):
    body = "\n\n".join("\n".join(d["lines"]) for d in describes)
    out = [line for block in pruned_header(header, body, drop) for line in block]  # blocks keep their blank lines
    while out and out[-1] == "":
        out = out[:-1]
    imports = [i for i, l in enumerate(out) if l.startswith("import")]
    if imports:  # the blank line after the imports went with a block left out
        end = next(i for i in range(imports[-1], len(out)) if out[i].rstrip().endswith(";"))
        if end + 1 < len(out) and out[end + 1] != "":
            out.insert(end + 1, "")
    return "\n".join(out) + "\n\n" + body + "\n"


def main():
    source = sys.argv[1]
    lines, newline = read(source)
    header, describes = parse(lines)
    if sys.argv[2] == "list":
        for d in describes:
            print(f"{len(d['lines']):5} {d['name']}")
        print(f"{len(describes)} describes, header {sum(len(b) for b in header)} lines")
        return
    with open(sys.argv[2], encoding="utf-8") as f:
        config = json.load(f)
    names = [d["name"] for d in describes]
    placed = [n for f in config["files"] for n in f["describes"]]
    assert len(set(names)) == len(names), "two describes of the same name: split by hand"
    assert sorted(placed) == sorted(names), f"placed {sorted(set(placed) ^ set(names))} wrongly"
    folder = sys.argv[3] if len(sys.argv) > 3 else os.path.dirname(os.path.abspath(source))
    for entry in config["files"]:
        picked = [d for d in describes if d["name"] in entry["describes"]]
        text = file_text(header, picked, entry.get("drop", []))
        path = os.path.join(folder, entry["file"])
        with open(path, "w", encoding="utf-8", newline="") as f:
            f.write(text.replace("\n", newline))
        print(f"{path}: {text.count(chr(10))} lines, {len(picked)} describes")


if __name__ == "__main__":
    main()
