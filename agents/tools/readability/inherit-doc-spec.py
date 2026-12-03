"""Writes an add-doc-comments.py spec giving <inheritdoc/> to the overrides and interface members of a folder.

    node agents/tools/readability/doc-warnings.mjs --folder <folder> > <tmp>/warnings.txt
    python -X utf8 agents/tools/readability/inherit-doc-spec.py <tmp>/warnings.txt [--project src/Sfe.Core] > <spec>
    python -X utf8 agents/tools/readability/add-doc-comments.py <spec>

Only the CS1591 lines whose member is an `override`, or bears the name of a member of an interface its type lists
(interfaces declared under `src/`, found by name, and a few of .NET: `BUILT_IN`), are written; the others are left for a spec written by hand.
Read the spec before applying it: a method of the same name as an interface member but not implementing it (another
overload) would get a tag that inherits nothing.
"""

import pathlib
import re
import sys

REPO = pathlib.Path(__file__).resolve().parents[3]
WARNING = re.compile(r"^(?P<file>.+?\.cs):(?P<line>\d+) CS1591 .*? member '(?P<member>.+)'$")
INTERFACE = re.compile(r"\binterface\s+(?P<name>I[A-Z]\w*)")
MEMBER = re.compile(r"(?P<name>\w+)\s*(?:<[^>]*>)?\s*(?:\(|\{|;|=>)")


# Interfaces of .NET the code implements, with the members a type writes for them.
BUILT_IN = {
    "IDisposable": {"Dispose"},
    "IAsyncDisposable": {"DisposeAsync"},
    "IComparer": {"Compare"},
    "IEqualityComparer": {"Equals", "GetHashCode"},
    "IEquatable": {"Equals"},
    "IEnumerable": {"GetEnumerator"},
    "IHostedService": {"StartAsync", "StopAsync"},
    "IComparable": {"CompareTo"},
}


PARENTS = {}


def interface_members():
    """Interface name -> the names of its members, from every interface declared under src/."""
    members = {name: set(names) for name, names in BUILT_IN.items()}
    for path in (REPO / "src").rglob("*.cs"):
        if "node_modules" in path.parts or "obj" in path.parts or "bin" in path.parts:
            continue
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        for found in INTERFACE.finditer(text):
            body_start = text.find("{", found.end())
            if body_start < 0:
                continue
            depth, end = 0, body_start
            for end in range(body_start, len(text)):
                depth += {"{": 1, "}": -1}.get(text[end], 0)
                if depth == 0:
                    break
            names = members.setdefault(found["name"], set())
            # The interfaces it extends: their members are its members too.
            PARENTS.setdefault(found["name"], set()).update(
                re.findall(r"\b(I[A-Z]\w*)\b", text[found.end() : body_start])
            )
            for line in text[body_start + 1 : end].splitlines():
                stripped = line.strip()
                if not stripped or stripped.startswith(("//", "[", "{", "}", "get", "set", "init")):
                    continue
                head = stripped.split("(")[0] if "(" in stripped else stripped
                match = MEMBER.search(head + ("(" if "(" in stripped else ""))
                if match:
                    names.add(match["name"])
    return members


def with_parents(interfaces):
    """The interfaces and every interface they extend."""
    found, todo = set(), list(interfaces)
    while todo:
        name = todo.pop()
        if name not in found:
            found.add(name)
            todo.extend(PARENTS.get(name, ()))
    return found


def member_name(member):
    head = member.split("(")[0]
    return re.sub(r"<[^>]*>", "", head).split(".")[-1]


def type_bases(lines, index, type_name):
    """The interfaces listed by the type declaration above lines[index]."""
    for top in range(index, -1, -1):
        if re.search(rf"\b(class|record|struct)\s+{re.escape(type_name)}\b", lines[top]):
            text = ""
            for line in lines[top:]:
                text += line + "\n"
                if "{" in line or line.rstrip().endswith(";"):
                    break
            return set(re.findall(r"\b(I[A-Z]\w*)\b", text.split("{")[0]))
    return set()


def main(warnings_path, project):
    members = interface_members()
    spec = {}
    for raw in open(warnings_path, encoding="utf-8"):
        found = WARNING.match(raw.strip())
        if not found:
            continue
        relative = found["file"].replace("\\", "/")
        path = REPO / project / relative
        lines = path.read_text(encoding="utf-8-sig").splitlines()
        index = int(found["line"]) - 1
        line = lines[index]
        name = member_name(found["member"])
        parts = re.sub(r"<[^>]*>", "", found["member"].split("(")[0]).split(".")
        if len(parts) < 2:
            continue  # a type: nothing to inherit
        type_name = parts[-2]
        inherits = " override " in f" {line.strip()} " or any(
            name in members.get(base, ()) for base in with_parents(type_bases(lines, index, type_name))
        )
        if inherits:
            anchors = spec.setdefault(f"{project}/{relative}", [])
            if line.strip() not in anchors:
                anchors.append(line.strip())
    for file, anchors in spec.items():
        print(f"@ {file}")
        for anchor in anchors:
            print(f"{re.split(r'\s=>(?:\s|$)', anchor)[0].rstrip()} => <inheritdoc/>")


if __name__ == "__main__":
    arguments = sys.argv[1:]
    chosen = "src/Sfe.Core"
    if "--project" in arguments:
        at = arguments.index("--project")
        chosen = arguments[at + 1]
        del arguments[at : at + 2]
    main(arguments[0], chosen)
