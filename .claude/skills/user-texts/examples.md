# Before and after, by kind of text

These pairs come from SFE's own texts. Each one names the habit that it shows (`SKILL.md` explains the habits). They
are illustrations: the right rewrite of another text depends on what that text says, so do not reuse their sentence
shapes as templates. Notice in each pair that the facts, the conditions and the names are the same before and after.

## Setting hints (one complete sentence, at most 200 characters)

| Before | After | Habit |
|---|---|---|
| File names that scans skip. One per line. | Scans skip every file that has one of these names. Write one name per line. | No verb in the sentence; a phrase in place of an instruction |
| Folder names (not paths) that scans skip, with everything inside them. One per line. | Scans skip every folder that has one of these names, with everything inside it. Write names, not paths, one per line. | No verb; an aside in the middle |
| Extensions played in the audio player. Other extensions open in a new tab. | Files with these extensions play in the audio player. Files with other extensions open in a new tab. | The shortened clause ("Extensions played in…") says that extensions are played; files are |
| Includes items marked hidden or system (on Linux and macOS, names starting with a dot), in listings and in scans. | Listings and scans then include the items that are marked hidden or system. On Linux and macOS, these are the items whose names start with a dot. | An aside in the middle; dropped "that are" |
| Indexes a folder in the background when someone opens it, that folder only, at most once every 10 minutes. | When someone opens a folder, SFE indexes that folder only, in the background, at most once every 10 minutes. | The condition comes first; the sentence names who acts |
| Higher is faster on SSDs and fast network drives; lower is gentler on spinning disks. | A higher number is faster on SSDs and fast network drives. A lower number is gentler on spinning disks. | A semicolon joining two ideas; the noun left out |

A hint that already reads well stays as it is: "Reads the start of each new or changed file to find duplicates and
recognise moved files." names what the setting does in one clear sentence.

## Help texts (`help`, read alone after a click on "?")

| Before | After | Habit |
|---|---|---|
| It makes scans slower, especially over the network. | Fingerprinting makes scans slower, especially over the network. | "It" has no noun in this text: the help is read alone |
| What the index already has of them stays as it is, never refreshed. | The index keeps what it already knows about these folders, but scans no longer update it. | "Them" has no noun; a clause shortened to two words |
| Files already in the index are read by the next scan. Videos and audio need ffmpeg, which makes scanning new ones slower. | The next scan reads the files that are already in the index. Videos and audio need ffmpeg, which makes scanning new videos and audio slower. | Dropped "that are"; the thing acts; "ones" could be files or videos |

## Paragraphs of the docs

**A description without a verb.**

- Before: Every folder kept out of scans, trickplay or thumbnails in the space, in one table (right `index.exclude`):
  the same lists as **Scans and previews…** in a folder's menu and the **Excluded folders** settings of Scanning,
  Thumbnails and Trickplay.
- After: This table shows every folder of the space that is kept out of scans, trickplay or thumbnail generation. It
  needs the right `index.exclude`. The table holds the same lists as **Scans and previews…** in a folder's menu and as the
  **Excluded folders** settings of Scanning, Thumbnails and Trickplay.

**A setting described as a fact, and a list item that lacks its activity** (corrections by the owner, 2026-12-01).

- Before: **Administration › Scanning** sets what scans leave out […]. This table shows every folder of the space
  that is kept out of scans, trickplay or thumbnails.
- After: **Administration › Scanning** sets what scans should leave out […]. This table shows every folder of the
  space that is kept out of scans, trickplay or thumbnail generation.

**Several ideas joined by a colon, brackets and "and".**

- Before: With **Index folders as they are opened** on, opening a folder is enough for its new files to get their
  tags, resolutions and durations and to be found by searches: the server indexes that folder in the background (the
  listing never waits for it) and the open listings refresh when the index changed.
- After: When **Index folders as they are opened** is on, opening a folder is enough: the folder's new files get
  their tags, resolutions and durations, and searches find them. The server indexes the folder in the background, so
  the listing never waits for it. The open listings refresh when the index has changed.

**A pronoun far from its noun, and two conditions in one sentence.**

- Before: Files indexed before it was on are read by the next scan; without ffmpeg, videos and audio are read once it
  is set up.
- After: The next scan reads the files that were indexed before the setting was turned on. Without ffmpeg, videos and
  audio are read once ffmpeg is set up.

**Steps written as a list of nouns.**

- Before: Changes your password (right `account.password`): your current one, then the new one twice, and **Change
  the password**.
- After: To change your password, type your current password, then type the new password twice, and click **Change
  the password**. This needs the right `account.password`.

**A question and an order in note form.**

- Before: Not you? End that session, or sign out everywhere and change your password.
- After: If that was not you, end that session, or sign out everywhere and change your password.

**An unusual phrase and a reason squeezed after a colon.**

- Before: A new password […] may be neither one of the 10 000 most used passwords nor the account's name: guessers
  try those first.
- After: A new password […] may be neither one of the 10 000 most used passwords nor the account's name, because
  people who guess passwords try those first.

## List items of the docs

| Before | After | Habit |
|---|---|---|
| A box per list, saved as soon as it is ticked or cleared; **Remove** takes the folder off every list. | Each list has a box. A change is saved as soon as you tick or clear the box. **Remove** takes the folder off every list. | No verb; a semicolon; nobody ticks the box |
| A folder renamed or deleted outside SFE shows **folder not found**: it can only be removed. | A folder that was renamed or deleted outside SFE shows **folder not found**. You can only remove it. | Dropped "that was"; the thing "is removed" in place of "you remove it" |
| Folders hidden from you by folder access are not listed. | Folders that folder access hides from you are not listed. | Dropped "that" |

## Table cells of the docs

| Before | After | Habit |
|---|---|---|
| A folder: lists it; a file: shows it in the viewer | Lists a folder, or shows a file in the viewer. | Colons and a semicolon in place of a sentence |
| File names skipped, one per line (e.g. `Thumbs.db`) | Scans skip every file that has one of these names. Write one name per line, for example `Thumbs.db` | No verb; who skips is not said |
| A server setting | This is a setting of the server | No verb |

A key or a right in brackets at the **end** of a cell or a sentence is fine, as in "… for example `Thumbs.db`
(`Sfe:Scan:IgnoredFiles`)". It is the aside in the middle of a sentence that breaks the reading.

## Toasts, errors and confirmations

The kinds table of `ui-texts.md` gives their forms ("Could not *verb* *object*: *reason*."). The habits appear in the
reason and in the explanation of a confirmation.

| Before | After | Habit |
|---|---|---|
| A code was sent less than a minute ago: wait a little before asking for another. | A code was sent less than a minute ago. Wait a little before you ask for another code. | The colon joins a fact and an instruction; "another" lacks its noun |
| Its browsers and devices must sign in again, and the links it gave to external players stop working. | The browsers and devices of this account must sign in again, and the links that the account gave to external players stop working. | The first sentence of a text has "its" with no noun; dropped "that" |

## Texts that stay short

Buttons, menu items, dialog titles, column headings and setting labels are phrases, not sentences. "Move to trash",
"Rename “holiday.jpg”", "Folders scanned at once" and "Ignored files" are right as they are.
