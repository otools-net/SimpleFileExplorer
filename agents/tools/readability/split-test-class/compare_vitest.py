"""Compares two Vitest JSON reports (the `vitest.json` that `node agents/tools/tests/run.mjs web` leaves in its
run folder): the same tests, by their describe titles and name (whatever file they are in), and their states.

usage: python compare_vitest.py <before vitest.json> <after vitest.json>
Exit code 1 when a test is missing, new, or in another state.
"""

import json
import sys
from collections import Counter


def tests(path):
    with open(path, encoding="utf-8") as f:
        report = json.load(f)
    return Counter(
        (" › ".join(t.get("ancestorTitles", []) + [t["title"]]), t["status"])
        for result in report["testResults"]
        for t in result["assertionResults"]
    )


def main():
    before, after = tests(sys.argv[1]), tests(sys.argv[2])
    missing, new = before - after, after - before
    for (name, status), count in sorted(missing.items()):
        print(f"missing: {name} [{status}] x{count}")
    for (name, status), count in sorted(new.items()):
        print(f"new: {name} [{status}] x{count}")
    print(f"before {sum(before.values())}, after {sum(after.values())}: {'same' if not missing and not new else 'DIFFERENT'}")
    sys.exit(0 if not missing and not new else 1)


if __name__ == "__main__":
    main()
