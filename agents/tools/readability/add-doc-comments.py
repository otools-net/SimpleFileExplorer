"""Adds <summary> doc comments above C# members, from a spec file written by hand.

    python -X utf8 agents/tools/readability/add-doc-comments.py <spec>

The spec names a file, then the members of that file to comment, one per line:

    @ src/Sfe.Core/Data/Entities/Access/Tenant.cs
    public int Id { => The library's id.
    public string Name { => Its name, shown to users.

The text before `=>` is the start of the member's line (indentation left out); the first such line without a doc
comment above it (attributes skipped) gets the comment. A `<param>` missing from a member that has a doc comment
(CS1573) is added at the end of that comment, in the order given, with ` :: `:

    public static async Task MarkFoldersAsync( :: db => The library's index. Comments longer than a line are wrapped at 120 characters.
A comment starting with `<inheritdoc` (`=> <inheritdoc/>`) is written as it is, without `<summary>`.
A `<summary>` for a member whose comment holds only `<param>` tags goes on top of that comment.
A blank line is added between a commented member and a member just above or below it. Each file keeps its line
endings. A line not found is reported, and the file is still written with the others.

`doc-warnings.mjs --folder <folder>` lists what is missing; the spec is written from it, reading each member.
"""

import re
import sys
import textwrap

WIDTH = 120


def comment_lines(indent, text):
    if text.startswith("<inheritdoc"):
        return [f"{indent}/// {text}"]
    one = f"{indent}/// <summary>{text}</summary>"
    if len(one) <= WIDTH:
        return [one]
    wrapped = textwrap.wrap(text, WIDTH - len(indent) - 4, break_long_words=False, break_on_hyphens=False)
    return [f"{indent}/// <summary>"] + [f"{indent}/// {line}" for line in wrapped] + [f"{indent}/// </summary>"]


def param_lines(indent, name, text):
    opening, closing = f'<param name="{name}">', "</param>"
    wrapped = textwrap.wrap(
        f"{opening}{text}{closing}", WIDTH - len(indent) - 4, break_long_words=False, break_on_hyphens=False
    )
    return [f"{indent}/// {line}" for line in wrapped]


def add_param(lines, anchor, name, text):
    for index, line in enumerate(lines):
        if not line.strip().startswith(anchor):
            continue
        top = index
        while top > 0 and lines[top - 1].strip().startswith("["):
            top -= 1
        if top == 0 or not lines[top - 1].strip().startswith("///"):
            continue
        indent = line[: len(line) - len(line.lstrip())]
        lines[top:top] = param_lines(indent, name, text)
        order_params(lines, top + len(param_lines(indent, name, text)))
        return True
    return False


def signature(lines, start):
    """The member's lines up to the bracket closing its parameter list."""
    depth, text = 0, ""
    for line in lines[start:]:
        text += line + "\n"
        depth += line.count("(") - line.count(")")
        if "(" in text and depth <= 0:
            break
    return text


def order_params(lines, top):
    """Puts the <param> tags of the comment above lines[top] in the order of the member's parameters."""
    start = top
    while start > 0 and lines[start - 1].strip().startswith("///"):
        start -= 1
    chunks, others, first, current = [], [], None, None
    for line in lines[start:top]:
        if line.strip().startswith('/// <param name="'):
            current = [line]
            chunks.append(current)
            first = len(others) if first is None else first
        elif current is not None:
            current.append(line)
        else:
            others.append(line)
        if current is not None and "</param>" in line:
            current = None
    member = top
    while lines[member].strip().startswith("["):
        member += 1
    text = signature(lines, member)
    text = text[text.find("(") :]

    def position(chunk):
        name = chunk[0].split('"')[1]
        found = re.search(rf"\b{re.escape(name)}\b", text)
        return found.start() if found else len(text)

    chunks.sort(key=position)
    lines[start:top] = others[:first] + [line for chunk in chunks for line in chunk] + others[first:]


def is_member(line):
    stripped = line.strip()
    return stripped != "" and not stripped.startswith(("//", "{", "[")) and stripped != "}"


def place(lines, anchor):
    for index, line in enumerate(lines):
        if not line.strip().startswith(anchor):
            continue
        top = index
        while top > 0 and lines[top - 1].strip().startswith("["):
            top -= 1
        if top > 0 and lines[top - 1].strip().startswith("///"):
            continue
        return top, index
    return None


def add_summary_on_top(lines, anchor, text):
    """A member whose comment has no <summary> (only <param> tags): the summary goes on top of that comment."""
    for index, line in enumerate(lines):
        if not line.strip().startswith(anchor):
            continue
        top = index
        while top > 0 and lines[top - 1].strip().startswith("["):
            top -= 1
        start = top
        while start > 0 and lines[start - 1].strip().startswith("///"):
            start -= 1
        block = "\n".join(lines[start:top])
        if start == top or "<summary>" in block or "<inheritdoc" in block:
            continue
        indent = line[: len(line) - len(line.lstrip())]
        lines[start:start] = comment_lines(indent, text)
        return True
    return False


def apply(path, entries):
    with open(path, encoding="utf-8-sig", newline="") as source:
        text = source.read()
    newline = "\r\n" if "\r\n" in text else "\n"
    lines = text.split(newline)
    missing = []
    for anchor, comment in entries:
        if " :: " in anchor:
            member_start, _, name = anchor.partition(" :: ")
            if not add_param(lines, member_start.strip(), name.strip(), comment):
                missing.append(anchor)
            continue
        found = place(lines, anchor)
        if found is None:
            if not add_summary_on_top(lines, anchor, comment):
                missing.append(anchor)
            continue
        top, member = found
        indent = lines[member][: len(lines[member]) - len(lines[member].lstrip())]
        after = member + 1
        if after < len(lines) and is_member(lines[after]) and lines[member].rstrip().endswith((";", "}", ",")):
            lines.insert(after, "")
        block = comment_lines(indent, comment)
        if top > 0 and is_member(lines[top - 1]) and lines[top - 1].rstrip().endswith((";", "}", ",")):
            block = [""] + block
        lines[top:top] = block
    with open(path, encoding="utf-8", newline="") as target:
        original_bom = target.read(1) == "﻿"
    with open(path, "w", encoding="utf-8-sig" if original_bom else "utf-8", newline="") as target:
        target.write(newline.join(lines))
    for anchor in missing:
        print(f"{path}: not found: {anchor}")
    return len(entries) - len(missing)


def main(spec_path):
    files = {}
    current = None
    with open(spec_path, encoding="utf-8") as spec:
        for raw in spec:
            line = raw.rstrip("\n")
            if not line.strip() or line.startswith("#"):
                continue
            if line.startswith("@ "):
                current = files.setdefault(line[2:].strip(), [])
                continue
            anchor, _, comment = line.partition(" => ")
            current.append((anchor.strip(), comment.strip()))
    added = sum(apply(path, entries) for path, entries in files.items())
    print(f"{added} comments added in {len(files)} files")


if __name__ == "__main__":
    main(sys.argv[1])
