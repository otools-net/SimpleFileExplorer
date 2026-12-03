"""Checks a split made by split_spec.py: every top-level describe of the original is in exactly one new file, line
for line (after Prettier), and the new files hold no other describe.

usage: python verify_spec.py <original copy.spec.ts> <new file.spec.ts>...
Exit code 1 when something differs.
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from split_spec import parse, read  # noqa: E402


def main():
    original = parse(read(sys.argv[1])[0])[1]
    found = {}
    for path in sys.argv[2:]:
        for d in parse(read(path)[0])[1]:
            found.setdefault(d["name"], []).append(d["lines"])
    ok = True
    for d in original:
        copies = found.get(d["name"], [])
        if copies != [d["lines"]]:
            ok = False
            print(f"differs or repeated: {d['name']} ({len(copies)} copies)")
    for name in sorted(set(found) - {d["name"] for d in original}):
        ok = False
        print(f"not in the original: {name}")
    print(f"{len(original)} describes: {'same' if ok else 'DIFFERENT'}")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
