---
name: user-texts
description: Write and rewrite the texts that SFE's users read, so that they sound like a person explaining the app and are understood on the first reading. Use before writing or editing any such text - a page of docs/, a label, a hint, an sfe-help text, a dialog, a toast, an empty state, a server problem detail, a right's name, a CHANGELOG line - and when asked to make existing texts easier to read, more natural or more human.
---

# Texts that users read

SFE's user texts have been correct but hard to read. They were written in a compressed style: words that grammar
allows to drop were dropped, several ideas shared one sentence, and the subject changed part-way through. This skill
describes the language to write instead, the habits to look for, and how to rewrite an existing text without changing
what it says.

It covers the manner of writing. The words to use (the glossary), UK spelling, punctuation and the rule for each kind
of text (button, hint, toast, error…) are in `agents/docs/development/ui-texts.md`. Read that note too; both apply.

## The reader

Write for a person who runs SFE at home for their family's photos and videos.

- English is often not their first language. They know everyday English and read it carefully, word by word. A
  sentence that leaves a word out, or that depends on an idiom, costs them a second reading.
- They read one text at a time, at the moment they need it: one hint under a setting, one paragraph found by a
  search. They have not read the rest of the page, and they do not know how SFE works inside.
- The texts are translated. A translator sees each text alone, and translation tools need complete sentences to find
  what each word belongs to.

The one test for every sentence: **could you say it aloud to this person, sitting next to them at the screen, and
would they understand it the first time?** Nobody says "Your own settings, used instead of the space's." to a person.
They say "These are your own settings. SFE uses them instead of the space's settings."

## Why the texts come out compressed

Knowing the causes helps you notice the habit in your own draft.

- You know the feature, so a shortened sentence feels complete to you. The reader does not have what you know.
- The agent notes in `agents/docs/` are terse on purpose (one fact per bullet). That style is right for those notes
  and wrong for users. Do not carry it over, and do not copy a sentence from a note into a user text.
- A hint has a limit of 200 characters. The answer to the limit is never to drop words: keep one complete sentence in
  the hint and move the rest to the `help` field.

## The habits to look for

Each habit below is a sign that a sentence may be hard, not a ban. A sentence that shows one of them and still
passes the test above can stay. All the examples come from SFE's texts. They show the habits; they are not patterns
to copy, and the right rewrite always depends on what the text says. More pairs, by kind of text, are in
[examples.md](examples.md).

### Dropped words

**Keep "that", "which" and "who".** When they are dropped, the reader meets two nouns in a row and must work out
where the second clause starts.

- Before: An administrator can revoke every link an account gave.
- After: An administrator can revoke every link that an account gave.

**Give every sentence a subject and a verb.** A description without a verb leaves the reader to guess what is being
said about the thing.

- Before: Under **Sessions**, the browsers and devices signed in to your account, the last used first.
- After: The **Sessions** list shows the browsers and devices that are signed in to your account. The one that was
  used most recently comes first.

**Write the whole clause.** Clauses shortened to "-ing" and "-ed" forms, or to a few words before a colon, read like
notes.

- Before: several selected: renamed together
- After: If several items are selected, they are renamed together.

**Say that a setting decides, not that something happens.** After "sets", "decides" or "chooses", the clause needs
"should" or "to". Without it, the clause reads as a plain fact, and the reader loses the link to the setting.

- Before: This page sets what scans leave out.
- After: This page sets what scans should leave out.

**Name the activity, not only the thing.** When a text is about work that SFE does, finish the phrase with the word
for that work ("generation", "scanning", "indexing"). Check every item of a list: each one must fit the words that
introduce the list.

- Before: every folder that is kept out of scans, trickplay or thumbnails
- After: every folder that is kept out of scans, trickplay or thumbnail generation

### Too much in one sentence

**One idea per sentence.** A sentence over about 25 words, or one with two colons, or with a semicolon, usually holds
several ideas. Give each idea its own sentence. Use at most one colon in a sentence, and prefer a full stop to a
semicolon.

- Before: Changes your password (right `account.password`): your current one, then the new one twice, and **Change
  the password**.
- After: To change your password, type your current password, then type the new password twice, and click **Change
  the password**. This needs the right `account.password`.

**Keep asides out of the middle.** A right's key, a setting's key or an exception placed in brackets between the
subject and its verb breaks the sentence. Finish the sentence, then give the aside a sentence of its own.

**Say the condition first, then what happens.** Start with "If" or "When". Say the rule before its exception.

- Before: A server may require it: an account concerned without one is taken, right after its password, to a page
  turning it on, and reaches nothing else until it does.
- After: A server can require the second step. If your account must have it and does not have it yet, SFE takes you
  to the page that turns it on, right after you type your password. You can't open anything else until you have
  turned it on.

### Who does what

**Choose one subject and keep it.** The best subject is the reader ("you") when the reader acts, and SFE or the
named thing when the app acts. A sentence in which a thing "is done" hides who does it.

- Before: SFE keeps only a fingerprint of it; a lost token is revoked and replaced.
- After: SFE keeps only a fingerprint of the token. If you lose a token, revoke it and make a new one.

**Make every pronoun easy to resolve.** "It", "its", "one", "them", "those" and "they" must point at one noun, and
that noun must be close by. A hint or a help text is read alone, so its first sentence must name the thing. When a
pronoun could point at two nouns, repeat the noun. Repeating a noun is not bad style here.

- Before: What the index already has of them stays as it is, never refreshed.
- After: The index keeps what it already knows about these folders, but scans no longer update it.

**Put steps in the order in which the reader does them**, one action per clause, each with its verb (type, click,
choose, open).

### Words

**Use the words that a person would say.** Replace a phrase that is unusual, literary or an idiom with the everyday
one. Keep every term of the glossary exactly as it is.

- Before: in groups kept apart by a line
- After: in groups, with a line between them
- Before: guessers try those first
- After: because people who guess passwords try those first

**Unpack stacked possessives and stacked nouns** when there are two or more in a row ("the space's groups' rights"):
use "of" or a "that" clause.

### Tables and lists

A table cell or a list item is read like any other text. Write it as a sentence or a clear phrase with its verb.
Introduce a list with a complete sentence.

- Before: A folder: lists it; a file: shows it in the viewer
- After: Lists a folder, or shows a file in the viewer.

## What not to do

- **Do not chop the text into very short sentences.** A row of four-word sentences is as tiring as one long
  sentence. When two ideas depend on each other, join them with "so", "because", "but" or "when".
- **Do not add anything.** No new facts, no reassurance, no "please", "simply", "just" or "easily", no introduction
  before the point. A rewrite says what the text said, in more words where the words were missing.
- **Do not make buttons, menu items, titles and setting labels into sentences.** They stay short phrases, as the
  kinds table of `ui-texts.md` says. This skill is about the texts that explain.
- **Do not formalise.** Contractions stay ("can't", "doesn't"), as `ui-texts.md` asks.

## Writing a new text

1. Decide what the reader needs to know at this place, and in what order. Write that, not everything you know.
2. Write it the way you would say it to the reader. Then check the draft against the habits above.
3. For a hint, keep one complete sentence that says what the setting does. Put the reasons, the examples and the
   exceptions in `help`.
4. Read every sentence alone, apart from its neighbours, and apply the test.

## Rewriting an existing text

1. Read the whole text to learn what it says. If a sentence can be understood in two ways, find the fact in the code
   or in the feature's note in `agents/docs/features/`. If you still can't tell, ask. Never choose a meaning by
   guessing.
2. Mark the sentences that you had to read twice, and those that show a habit.
3. Rewrite each one with the smallest change that passes the test: first add the missing words, then split the
   sentence, and reorder it only when those two are not enough. Meaning drifts most when a sentence is restructured.
4. Compare the new text with the old one, sentence by sentence. These must be unchanged: every fact and number, every
   condition, the scope ("all", "some", "only", "every"), the strength ("must", "can", "may", "never"), each name of
   a button, page, right or setting, and what each pronoun pointed at.
5. Leave alone the sentences that already read well. A rewrite is not a reason to reword everything.
6. Follow [rewriting.md](rewriting.md) for what else changes with a text: translation ids, tests that find elements
   by their text, screenshots, links to headings, the changelog.

`node agents/tools/texts/find-hard-sentences.mjs` lists the sentences that show a mechanical sign of the habits and
counts them per file (`agents/tools/texts/README.md`). Use it to choose where to start and to see what is left. It
can't tell whether a sentence reads naturally: that judgement is yours.

## Where these rules come from

They are the common rules of the published guides on writing English for readers of other languages and for
translation: tekom's *English for Non-Native Writers*, the edX guide to global English, GitHub Docs' "Writing content
to be translated" and ASD-STE100 Simplified Technical English. One of their rules is not followed here: they avoid
contractions, and SFE keeps them.
