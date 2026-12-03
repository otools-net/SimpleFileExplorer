"""Splits one C# test class into several files, moving its members as they are.

usage: python split_class.py <Source.cs> list                    # the members: T for a test, its lines, its name
       python split_class.py <Source.cs> <config.json> [<dir>]   # writes the files (default: the source's folder)

Run it on a copy of the source kept outside the folder written to (the source itself is rewritten when it is one
of the files of the config). The config (see sample-config.json):

    {"classes": [{"file": "X.cs", "keep_doc": false, "doc": "/// <summary>…</summary>",
                  "attributes": "[TestClass]", "declaration": "public sealed class X",
                  "members": ["Field", "TestContext", "InitializeAsync", "ATest", "AHelper"]}],
     "header": null}

- A member is what lies between blank lines at the class's indentation: its comments, attributes and body. Fields
  written without a blank line between them are one member, named after the first.
- Every member is placed at least once (a fixture may go to several classes), a [TestMethod] exactly once; each
  file keeps the source's order.
- `header` (usings and namespace) defaults to the source's: drop the usings a file does not need afterwards with
  `dotnet format style Sfe.slnx --diagnostics IDE0005 --severity info --include <files>`.
- `keep_doc` keeps the source's doc comment above the class (the main file of a partial class).
"""

import json
import os
import re
import sys

DECL = re.compile(r"^    (public|private|internal|protected|static|const|readonly|sealed|file|async)\b")
CLOSERS = ("}", ")", "};", "];")


def read(path):
    with open(path, encoding="utf-8-sig", newline="") as f:
        text = f.read()
    newline = "\r\n" if "\r\n" in text else "\n"
    return text.replace("\r\n", "\n").split("\n"), newline


def blank_separated(body):
    chunks, current = [], []
    for line in body:
        if line == "":
            if current:
                chunks.append(current)
                current = []
            continue
        current.append(line)
    if current:
        chunks.append(current)
    return chunks


def starts_member(line):
    return line.startswith("    ") and not line.startswith("     ") and line.strip() not in CLOSERS


def merge_inner_blanks(chunks):
    """A blank line inside a member (deeper lines or a closing brace after it) does not end it."""
    merged = []
    for chunk in chunks:
        if merged and not starts_member(chunk[0]):
            merged[-1] = merged[-1] + [""] + chunk
        else:
            merged.append(chunk)
    return merged


def member_name(chunk):
    decl = next(l for l in chunk if DECL.match(l))
    head = decl.split("=")[0]
    found = re.search(r"(\w+)\s*(<[^>]*>)?\s*\(", head) if "(" in head else None
    return found.group(1) if found else re.search(r"(\w+)\s*(;|\{|$)", head.strip()).group(1)


def parse(lines):
    """(header lines, doc and attribute lines of the class, members)."""
    start = next(i for i, l in enumerate(lines) if re.match(r"^(public|internal) (sealed )?(partial )?class ", l))
    top = start
    while top > 0 and (lines[top - 1].startswith("[") or lines[top - 1].startswith("///")):
        top -= 1
    assert lines[start + 1] == "{", f"expected '{{' after the class line, found {lines[start + 1]!r}"
    end = max(i for i, l in enumerate(lines) if l == "}")
    members, pending = [], []
    for chunk in merge_inner_blanks(blank_separated(lines[start + 2 : end])):
        if not any(DECL.match(l) for l in chunk):
            pending += chunk + [""]  # comments alone belong to the next member
            continue
        is_test = any(l.strip().startswith("[TestMethod") for l in chunk)
        members.append({"name": member_name(chunk), "lines": pending + chunk, "test": is_test})
        pending = []
    assert not pending, f"comments after the last member: {pending}"
    return lines[:top], lines[top:start], members


def check_placement(config, members):
    names = [m["name"] for m in members]
    duplicates = {n for n in names if names.count(n) > 1}
    used = {}
    for cls in config["classes"]:
        for name in cls["members"]:
            assert name in names, f"unknown member {name}"
            assert name not in duplicates, f"several members named {name} (overloads): split by hand"
            used[name] = used.get(name, 0) + 1
    for m in members:
        count = used.get(m["name"], 0)
        assert count >= 1, f"member not placed: {m['name']}"
        assert not m["test"] or count == 1, f"test placed {count} times: {m['name']}"


def file_lines(cls, header, class_head, members):
    out = list(header) + [""]
    if cls.get("keep_doc"):
        out += [l for l in class_head if not l.startswith("[")]
    if cls.get("doc"):
        out += cls["doc"].split("\n")
    out += cls["attributes"].split("\n") if cls.get("attributes") else []
    out += [cls["declaration"], "{"]
    wanted = set(cls["members"])
    picked = [m for m in members if m["name"] in wanted]
    for i, m in enumerate(picked):
        if i:
            out.append("")
        out += m["lines"]
    return out + ["}", ""], sum(m["test"] for m in picked)


def main():
    source = sys.argv[1]
    lines, newline = read(source)
    header, class_head, members = parse(lines)
    if sys.argv[2] == "list":
        for m in members:
            print(f"{'T' if m['test'] else '-'} {len(m['lines']):4} {m['name']}")
        print(f"{len(members)} members, {sum(m['test'] for m in members)} tests")
        return
    with open(sys.argv[2], encoding="utf-8") as f:
        config = json.load(f)
    check_placement(config, members)
    head = header if config.get("header") is None else config["header"].split("\n")
    while head and head[-1] == "":
        head = head[:-1]
    folder = sys.argv[3] if len(sys.argv) > 3 else os.path.dirname(os.path.abspath(source))
    for cls in config["classes"]:
        out, tests = file_lines(cls, head, class_head, members)
        path = os.path.join(folder, cls["file"])
        with open(path, "w", encoding="utf-8", newline="") as f:
            f.write(newline.join(out))
        print(f"{path}: {len(out) - 1} lines, {tests} tests")


if __name__ == "__main__":
    main()
