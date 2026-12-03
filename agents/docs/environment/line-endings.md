# Line endings and shell editing

- The index is all LF; working copies are mostly LF, a few may be CRLF. Keep each file's existing endings.
- The root `.editorconfig` says `end_of_line = lf` (`.cmd`: CRLF; `tests/samples/`: untouched), so editors and
  `dotnet format` write LF: a working copy that was CRLF becomes LF when saved, which is what the index holds.
- List with `git ls-files --eol`, check one with `file` (Git Bash `grep` doesn't see `\r`).
- `dotnet ef migrations add` writes CRLF (with BOM): normalise the new files and the snapshot to LF
  (`sed -i 's/\r$//'`).
- `sed`/`perl` multi-line edits silently miss on CRLF files, and inserted lines come out LF: prefer the Edit tool,
  check `git diff --stat`, normalise with `sed -i 's/\r*$/\r/'`.
- New `.sh` files need LF (`.gitattributes`); `.cmd` files are CRLF (`.gitattributes`).
- Git Bash's `perl` reading a CRLF file through stdin drops the CRs, `awk` too; a heredoc holding `'` inside
  `$(…)`/quotes breaks the whole command: write long files with the Write tool.
- Git Bash also rewrites arguments that look like paths (`printf '>nul'` came out `>/dev/null`) and heredocs swallow
  `\\`: write batch files and scripts with backslashes with the Write tool too. (A `'\\r\\n'` in a node script
  written through `cat <<'EOF'` came out as a real line break inside the string.)
- `node -e "…"` in Git Bash: backticks inside the double quotes are command substitution (template literals and
  Markdown code vanish, "No such file or directory"): put such edits in a script written with the Write tool.
- `warning: in the working copy of '…', LF will be replaced by CRLF` on every git command touching a changed LF file is
  harmless noise from the system gitconfig's `core.autocrlf=true` (commits stay LF): don't convert files to "fix" it;
  run git as `git -c core.safecrlf=false …` (e.g. `diff`, `status`, `add`) to keep the output clean.

## Code written through the Bash tool

- Code generated through the Bash tool (`node -e`, heredocs) loses `\` line continuations and `\n` escapes
  (they become real breaks or vanish; a regex `\b` became an invisible backspace in a spec): write texts with the
  Write / Edit tools.
- Edit scripts (`rep(old, new)` over a file) are safest written to the scratchpad with the Write tool and run with
  `node <file>`: a long quoted heredoc failed in the Bash tool ("unexpected EOF while looking for matching `'`").
- `/tmp` in a Bash command is not `/tmp` for `node -e`: pass such paths as arguments, or use `$TEMP`.
- Count line lengths by characters (`[...line].length`): `awk length` counts bytes, and `“ ”` are 3 each.
