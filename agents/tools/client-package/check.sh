#!/usr/bin/env bash
# Checks the packed Otools.Net.Sfe.Client before it is published (README.md): the .nupkg and .snupkg of one version in a folder.
#   bash agents/tools/client-package/check.sh <folder> <version> [--no-sourcelink]
# --no-sourcelink: for a clone whose remote is not a github.com address (an SSH alias), where SourceLink is empty.
# Needs unzip (Git Bash and GitHub's Ubuntu runners have it).
set -euo pipefail

folder="$1"
version="$2"
sourcelink="${3:-}"
nupkg="$folder/Otools.Net.Sfe.Client.$version.nupkg"
snupkg="$folder/Otools.Net.Sfe.Client.$version.snupkg"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
failures=0

fail() { echo "::error::client-package: $1"; failures=$((failures + 1)); }
has() { grep -q -- "$2" "$1" || fail "$3"; }

for file in "$nupkg" "$snupkg"; do
    [ -f "$file" ] || { echo "::error::client-package: $file is missing"; exit 1; }
done
unzip -q "$nupkg" -d "$work/n"
unzip -q "$snupkg" -d "$work/s"

nuspec="$work/n/Otools.Net.Sfe.Client.nuspec"
has "$nuspec" "<id>Otools.Net.Sfe.Client</id>" "the package id is not Otools.Net.Sfe.Client"
has "$nuspec" "<version>$version</version>" "the package version is not $version"
has "$nuspec" '<license type="expression">MIT</license>' "no MIT licence expression"
has "$nuspec" "<readme>README.md</readme>" "no readme named"
has "$nuspec" "<projectUrl>https://github.com/otools-net/SimpleFileExplorer</projectUrl>" "no project page"
has "$nuspec" '<repository type="git" url="https://github.com/otools-net/SimpleFileExplorer"' "no repository"
grep -q 'commit="[0-9a-f]\{40\}"' "$nuspec" || fail "the repository names no commit"
[ -f "$work/n/README.md" ] || fail "README.md is not in the package"

for target in netstandard2.0 net8.0; do
    for file in "lib/$target/Sfe.Client.dll" "lib/$target/Sfe.Client.xml"; do
        [ -f "$work/n/$file" ] || fail "$file is not in the package"
    done
    pdb="$work/s/lib/$target/Sfe.Client.pdb"
    [ -f "$pdb" ] || { fail "lib/$target/Sfe.Client.pdb is not in the symbols package"; continue; }
    if [ "$sourcelink" != "--no-sourcelink" ]; then
        grep -a -q 'https://raw.githubusercontent.com/otools-net/SimpleFileExplorer/[0-9a-f]\{40\}/' "$pdb" ||
            fail "the $target symbols have no SourceLink map to a commit on GitHub"
    fi
done

if [ "$failures" -gt 0 ]; then
    echo "client-package: $failures problem(s) in Otools.Net.Sfe.Client $version"
    exit 1
fi
echo "client-package: Otools.Net.Sfe.Client $version is ready to publish"
