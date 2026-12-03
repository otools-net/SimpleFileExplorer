"""Finds C# methods returning Task or ValueTask whose name lacks the Async suffix, and renames them.

    python -X utf8 agents/tools/readability/async-suffix.py list src/Sfe.Api src/Sfe.Core
    python -X utf8 agents/tools/readability/async-suffix.py rename src/Sfe.Api/Endpoints --skip Detached.Run
    python -X utf8 agents/tools/readability/async-suffix.py uses src/Sfe.Api src/Sfe.Core

`rename` adds `Async` to each declaration found, then builds the solution (with the documentation file, so that
crefs are checked too) and renames the uses the build names (CS0103, CS0117, CS1061, CS1574; CS0119 and CS0305
when the old name is also a type's, as `List` or `File`) at a file, line and column holding an old name, round by
round until the build has no such error. `uses` runs only that second step, taking as old names those of every
`…Async` method declared under the roots. Each file keeps its line endings. A method whose new name a declaration
of its class already has is reported and left alone.
"""

import argparse
import os
import re
import subprocess
import sys

MODIFIERS = r'(?:(?:public|private|protected|internal|static|async|override|virtual|abstract|sealed|new|extern|partial)\s+)'
DECLARATION = re.compile(
    r'^(\s*' + MODIFIERS + r'+(?:Task|ValueTask)(?:<[^()]*?>)?\s+)([A-Z]\w*)(\s*(?:<[^>]*>)?\s*\()'
)
SKIPPED_FOLDERS = ('Migrations', 'AccessMigrations', 'Generated', os.sep + 'obj', os.sep + 'bin')
ERROR = re.compile(r'^(.+?\.cs)\((\d+),(\d+)\): (?:error|warning) (CS0103|CS0117|CS0119|CS0305|CS1061|CS1574):')


def read(path):
    with open(path, encoding='utf-8-sig', newline='') as file:
        text = file.read()
    with open(path, 'rb') as file:
        bom = file.read(3) == b'\xef\xbb\xbf'
    return text, bom


def write(path, text, bom):
    with open(path, 'w', encoding='utf-8-sig' if bom else 'utf-8', newline='') as file:
        file.write(text)


def sources(roots):
    for root in roots:
        for folder, _, files in os.walk(root):
            if any(part in folder for part in SKIPPED_FOLDERS):
                continue
            for name in sorted(files):
                if name.endswith('.cs'):
                    yield os.path.join(folder, name)


def class_files(path):
    """The files of the class `path` declares: partial files share the part of the name before the first dot."""
    folder, name = os.path.split(path)
    stem = name.split('.')[0]
    return [os.path.join(folder, n) for n in os.listdir(folder) if n.endswith('.cs') and n.split('.')[0] == stem]


def found(roots, skip):
    for path in sources(roots):
        stem = os.path.basename(path).split('.')[0]
        text, _ = read(path)
        for number, line in enumerate(text.splitlines(), 1):
            match = DECLARATION.match(line)
            if match and not match.group(2).endswith('Async') and f'{stem}.{match.group(2)}' not in skip:
                yield path, number, match.group(2)


def rename_declarations(roots, skip):
    renamed = set()
    for path, number, name in list(found(roots, skip)):
        taken = re.compile(r'^\s*' + MODIFIERS + r'+[\w<>\[\]?, ]+\s' + name + r'Async\s*[<(]', re.M)
        if any(taken.search(read(p)[0]) for p in class_files(path)):
            print(f'left alone (its class has {name}Async): {path}:{number}')
            continue
        text, bom = read(path)
        lines = text.splitlines(keepends=True)
        lines[number - 1] = DECLARATION.sub(lambda m: m.group(1) + m.group(2) + 'Async' + m.group(3),
                                            lines[number - 1], count=1)
        write(path, ''.join(lines), bom)
        renamed.add(name)
    return renamed


def declared_async(roots):
    """The names, without their suffix, of the `…Async` methods returning Task or ValueTask under `roots`."""
    names = set()
    for path in sources(roots):
        for line in read(path)[0].splitlines():
            match = DECLARATION.match(line)
            if match and match.group(2).endswith('Async'):
                names.add(match.group(2)[: -len('Async')])
    return names


def build(solution):
    result = subprocess.run(
        ['dotnet', 'build', solution, '-p:SfeSkipWebClient=true', '-p:GenerateDocumentationFile=true',
         '-p:NoWarn=CS1591%3BCS1573', '-clp:NoSummary'],
        capture_output=True, text=True, encoding='utf-8', errors='replace')
    return result.stdout.splitlines()


def fix_uses(solution, renamed):
    for round_number in range(1, 30):
        fixes = {}
        for line in build(solution):
            match = ERROR.match(line.strip())
            if match:
                path, row, column = match.group(1), int(match.group(2)), int(match.group(3))
                fixes.setdefault(path, set()).add((row, column))
        changed = 0
        for path, places in fixes.items():
            text, bom = read(path)
            lines = text.splitlines(keepends=True)
            # From the end of each line, so that earlier columns stay right.
            for row, column in sorted(places, reverse=True):
                line = lines[row - 1]
                start = column - 1
                match = re.compile(r'[A-Za-z_]\w*').match(line, start)
                if not match:
                    continue
                name = match.group(0)
                # A cref's column may point at its start: the old name may follow a type and a dot.
                if name not in renamed:
                    cref = re.compile(r'(?:[\w.]+\.)?([A-Za-z_]\w*)').match(line, start)
                    if not cref or cref.group(1) not in renamed:
                        continue
                    start, name = cref.start(1), cref.group(1)
                lines[row - 1] = line[:start] + name + 'Async' + line[start + len(name):]
                changed += 1
            write(path, ''.join(lines), bom)
        print(f'round {round_number}: {changed} use(s) renamed')
        if not changed:
            return


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('action', choices=['list', 'rename', 'uses'])
    parser.add_argument('roots', nargs='+')
    parser.add_argument('--skip', default='', help='Class.Method names to leave, comma-separated')
    parser.add_argument('--solution', default='Sfe.slnx')
    args = parser.parse_args()
    skip = {s for s in args.skip.split(',') if s}
    if args.action == 'list':
        hits = list(found(args.roots, skip))
        for path, number, name in hits:
            print(f'{path}:{number} {name}')
        print(f'{len(hits)} method(s)')
        return
    if args.action == 'uses':
        renamed = declared_async(args.roots)
    else:
        renamed = rename_declarations(args.roots, skip)
        print(f'{len(renamed)} name(s) renamed in their declarations')
    fix_uses(args.solution, renamed)


if __name__ == '__main__':
    sys.exit(main())
