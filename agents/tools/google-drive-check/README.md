# Google Drive check with a real account

The suites never call Google (`FakeGoogleDrive`). Before a release with Google Drive, someone with a Google account
runs this list by hand on a scratch install ([running-the-app](../../docs/environment/running-the-app.md)) and notes
the date and SFE version in the release's notes. Nothing here is automated: it needs a person to sign in at Google.
What SFE does with Google Drive: [google-drive](../../docs/features/google-drive.md).

## Setup

1. Google Cloud console: a new project, **Google Drive API** enabled, the consent screen (Google Auth Platform) with
   the scope `https://www.googleapis.com/auth/drive`, the test account added as a test user (the app stays in
   **Testing**: its sign-ins end after 7 days).
2. **Clients**: an OAuth client, type **Web application**. In SFE, Administration › Connections › Providers ›
   Google Drive: copy the **Return address** into its authorised redirect URIs (SFE opened at `http://localhost:…`
   or an `https` address).
3. Type the **Client ID**, **Save**: still "Not set up", the secret hint says it is required. Save the client secret:
   "Offered".
4. **Test**: "accepts". A wrong secret: "refused". Put the right one back.

## Sign-in (6.5a)

- [ ] My account › Connections › Add, Google Drive: only **come back here** is offered; Google asks to allow (the
  consent page lists "See, edit, create and delete all of your Google Drive files"), the browser lands on My account
  with "Connected."; the row shows the Google e-mail.
- [ ] Refuse at Google (Cancel): back with "did not give access", nothing made.
- [ ] **Sign in again** with the same account: "Signed in again."; with another account: the message about another
  account.
- [ ] At myaccount.google.com › Security › Third-party connections: remove SFE's access. The next listing says the
  connection must be signed in to again.
- [ ] The add-a-connection wizard as a server administrator with Google Drive's secret removed: Google Drive is not
  among the kinds to set up on the way.
- [ ] The server's log: no token, code or e-mail address in any line.

## Writes and uploads (6.5b)

- [ ] New folder, rename (F2), batch rename; a name taken asks; the change shows at drive.google.com.
- [ ] Delete a file and a folder: both in Google Drive's trash, restorable there.
- [ ] Move a file into another folder, and between My Drive and a shared drive (a folder into a shared drive may be
  refused by Google: the message names the reason).
- [ ] Copy a folder holding a subfolder and a Google Doc inside the connection: everything copied, names kept.
- [ ] Upload a 100 MB file and a folder from the desktop; reload mid-upload and drop it again: it goes on. While the
  last part lands, `name.….sfe-partial` shows briefly at drive.google.com, then the real name with the file's date.
- [ ] Upload an empty file: it is made, 0 bytes.
- [ ] Upload a file whose name is taken: keep both gives `name (2).ext`; replace puts the old one in the trash.
- [ ] Copy a file from the library onto a name taken in the connection, keep both: the copy lands as `name (2)`, no
  `.sfe-partial` left behind.
- [ ] Copy and move between the library and the connection (operations panel), md5 checked.

## Thumbnails and changes (6.5c)

- [ ] A folder of photos, videos, a PDF and a Google Doc: each shows Google's thumbnail; a photo's Properties show its
  width and height (a photo taken upright with a phone: as seen), a video its length.
- [ ] The server's log while thumbnails load: calls to `*.googleusercontent.com` only, no link written in full.
- [ ] Index the connection (Run now), then at drive.google.com: add a file, rename a folder holding a tagged file,
  move a folder in from outside the connection's folder, trash a file, delete one for good (trash emptied). The next
  sync is short (changes, no listing): the renamed folder's file keeps its tag, the moved-in folder's files are
  searchable, the trashed and deleted ones are gone.
- [ ] A connection showing every shared drive: be added to a new shared drive; the next sync lists everything again
  once (log line: the provider reset the change cursor).
- [ ] Not checked against Google yet: the answer to a page token Drive no longer knows (taken as a reset when 400 or
  404), and that `changes` without `driveId` brings My Drive's changes only.

## Browse and download (6.5a)

- [ ] The connection opens on **My Drive** and **Shared drives**; a shared drive the account is a member of lists
  its files. A connection whose folder is `My Drive/<a folder>` opens there.
- [ ] Two files of one name in a folder (upload the same file twice at drive.google.com): both listed, each with the
  start of its id (`name [~…].ext`), each opening its own content. A file named with a `/` shows `∕` and opens.
- [ ] A folder of more than 1000 items: scrolling loads every item once.
- [ ] A video seeks (ranged reads); a photo and a PDF open; Download one file, several and a folder as one zip; a
  Google Doc is listed in `SFE - left out.txt`, and opening one says it can't be downloaded yet.
- [ ] Properties of a file: size, date, md5 (compare with drive.google.com's details or the API explorer).
- [ ] The sidebar's storage bar for the connection: used and total as Google One shows them.
- [ ] Rename a folder at drive.google.com: SFE shows the new name at the next listing; the old path stops opening
  within two minutes.
