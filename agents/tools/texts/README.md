# Texts: finding sentences that may be hard to read

File: `find-hard-sentences.mjs`. The rules it serves: the `user-texts` skill (`.claude/skills/user-texts/`) and
`agents/docs/development/ui-texts.md`.

It reads the user docs (`docs/**/*.md`) and the client's English texts (`src/Sfe.Web/src/locale/messages.xlf`), cuts
them into sentences and lists those that show a mechanical sign of the habits that the skill describes. It writes
nothing. Node.js 22+ and its own packages, installed once:

```sh
npm install --prefix agents/tools/texts
```

```sh
# every docs page and the client's texts: the count per file, the highest first, and the count per sign
node agents/tools/texts/find-hard-sentences.mjs

# one or more files: each listed sentence with its line, its signs and its length, then the counts
node agents/tools/texts/find-hard-sentences.mjs docs/administration/scanning.md

# every file with its sentences (long); --words changes the length limit (30 words by default)
node agents/tools/texts/find-hard-sentences.mjs --list --words 25
```

| Sign | Listed when |
|---|---|
| `long` | The sentence has more words than the limit |
| `chain` | It has two or more colons or semicolons |
| `aside` | Brackets hold three words or more and three words or more follow them in the sentence |
| `no-verb` | A paragraph's sentence of four words or more ends with a full stop and has no verb |
| `that?` | A noun is directly followed by the subject and verb of another clause ("every link an account gave") |

- **It points at candidates only.** A listed sentence may be fine, and a hard sentence may not be listed (a pronoun
  far from its noun, an unusual word, a subject that changes). Whether a sentence reads naturally is judged by
  reading it. A count of zero is not a goal.
- `no-verb` and `that?` use the word classes that the `compromise` package guesses. It takes some verbs for nouns
  ("SFE indexes a folder…" is listed as `no-verb`) and some time words for clauses, so expect wrong listings.
- Code spans count as the one word "code": keys and commands are not prose. Code blocks and headings are left out.
  Table cells are read, without the `no-verb` sign (many cells are phrases on purpose).
- In `messages.xlf`, the line is the line of the `<source>` element; placeholders count as the word "value". Labels
  and buttons are in the file too: only texts that end with a full stop can be listed as `no-verb`.
- Sentences are cut by `parse-english`, Markdown is read by `remark-parse` with `remark-gfm` (tables).
- First run on 2026-12-01: 1,149 of 8,127 sentences listed (206 in `messages.xlf`; the docs pages with the most are
  `administration/connections.md` 97, `user-guide/managing-files.md` 92, `user-guide/browsing.md` 64).
