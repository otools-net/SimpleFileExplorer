"""Checks a split made by split_class.py: every member of the original is in the new files, line for line, and
every test exactly once.

usage: python verify.py <original copy.cs> <new file.cs>...
Run it after `dotnet format` (it reads the members, not the usings). Exit code 1 when something differs.
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from split_class import parse, read  # noqa: E402


def main():
    original = parse(read(sys.argv[1])[0])[2]
    found = {}
    for path in sys.argv[2:]:
        for m in parse(read(path)[0])[2]:
            found.setdefault(m["name"], []).append(m["lines"])
    ok = True
    for m in original:
        copies = found.get(m["name"], [])
        if m["lines"] not in copies or (m["test"] and len(copies) != 1):
            ok = False
            print(f"differs or repeated: {m['name']} ({len(copies)} copies)")
    for name in sorted(set(found) - {m["name"] for m in original}):
        ok = False
        print(f"not in the original: {name}")
    print(f"{sum(m['test'] for m in original)} tests: {'same' if ok else 'DIFFERENT'}")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
