# Connecting a Google Drive, step by step

This page takes you from nothing to a Google Drive open in SFE's sidebar. There are three parts:

1. [Register SFE at Google](#part-1-register-sfe-at-google): once per server, by whoever runs it, in Google Cloud's
   console.
2. [Set up Google Drive in SFE](#part-2-set-up-google-drive-in-sfe): once per server, by a server administrator.
3. [Connect an account](#part-3-connect-an-account): by each person, space or server that wants a Google Drive.

Parts 1 and 2 take about fifteen minutes the first time. After that, connecting another account (part 3) takes a
minute. The reference for each screen is on [Connections](connections.md).

## Before you start

- **The address people reach SFE by.** Google sends people back to SFE after they sign in, and it accepts only
  `https://` addresses, or `http://localhost` for SFE used on the same computer. A server reached as
  `http://192.168.1.20:5000` needs an `https` address in front of it first (a reverse proxy,
  [installation](../installation.md)). Do every SFE step below through that address.
- **A Google account** to own the registration in Google Cloud. It doesn't have to be the account whose files you
  connect.
- **A server administrator's account** in SFE, for part 2.

## Part 1: register SFE at Google

Google lets an app reach someone's Drive only once the app is registered in a Google Cloud project. The project is
free. You don't need billing, a credit card or a published app.

### 1. Copy SFE's return address

In SFE, open **Administration › Connections › Providers** and the **Google Drive** tab. Under **Return address**,
**Copy** copies the address Google must send people back to, something like
`https://files.example.org/api/connections/oauth/callback`. Keep it for step 5.

![The Google Drive tab of Administration › Connections › Providers](../images/admin-connections-google-drive.png)

### 2. Make a project

Open Google Cloud's console (`console.cloud.google.com`) and sign in. Open the project list at the top of the page and
pick **New project**. Give it a name (`SFE`, for example), then **Create**, and make sure the new project is the one
selected at the top.

### 3. Enable the Google Drive API

In **APIs & Services › Library**, search for **Google Drive API**, open it and click **Enable**.

### 4. Set up the consent screen

The consent screen is the page Google shows when someone connects their Drive to SFE. Open **Google Auth Platform**
(**APIs & Services › OAuth consent screen** leads there too), then **Get started** if the project has none yet:

- **App information**: the app's name, as people will see it on the consent page (`SFE at home`), and a support
  e-mail address.
- **Audience**: **External** lets any Google account connect. **Internal** appears only in a Google Workspace
  organisation and keeps the app to its accounts.
- **Contact information**: your e-mail address. Then agree and **Create**.

Then:

- Under **Data access**, **Add or remove scopes**, and add `https://www.googleapis.com/auth/drive` (type it under
  **Manually add scopes** if the list doesn't show it). It is the "see, edit, create and delete all of your Google
  Drive files" scope: SFE browses, uploads, renames and deletes, so it needs all of it. **Save**.
- Under **Audience**, while the app's status is **Testing**, add each Google account that will connect as a **test
  user**. Only test users can connect while the app is in Testing.

> **Testing or published.** While the app is in **Testing**, Google ends each sign-in after **7 days**, and the
> connection then shows **Sign in again**. To keep sign-ins, **Publish app** under **Audience**. A published app that
> Google hasn't verified still works: its consent page warns "Google hasn't verified this app", and the person
> signing in clicks **Advanced** and goes on. Verification is only needed if the app is meant for the public.

### 5. Make the OAuth client

Under **Google Auth Platform › Clients**, click **Create client**:

- **Application type**: **Web application**.
- **Name**: anything (`SFE server`).
- **Authorised redirect URIs**: **Add URI**, and paste the return address copied in step 1, exactly as it is (same
  `https`, host name, port and sub-folder).

Click **Create**. Google shows the **Client ID** (it ends in `.apps.googleusercontent.com`) and the **Client
secret**. Copy both now: Google may not show the secret again, and if it's lost you have to add a new one to the
client.

## Part 2: set up Google Drive in SFE

### 6. Type the client ID and secret

Back on **Administration › Connections › Providers**, on the **Google Drive** tab:

1. Type the **Client ID** and **Save**.
2. Type the **Client secret** under **App secret** and **Save secret**. Google always asks for it: the tab says
   **Required** until it is set. SFE keeps it in a file only the server can read, never shows it again and leaves it
   out of [backups](system.md): type it again after restoring a backup on another computer. A server can instead
   take both from its [configuration](../configuration.md) (`Sfe:Connections:google-drive:ClientId` and
   `ClientSecret`).
3. **Test**: "Google accepts the client ID and secret." If Google refuses them, check that you copied the whole ID
   and the right secret.

The tab is now marked **Offered**.

### 7. Allow Google Drive and the levels you want

On **Administration › Connections › Settings**, on the server's level:

- **Kinds allowed**: **All kinds**, or **Google Drive** ticked.
- **Levels allowed**: the [levels](connections.md#levels) connections may have. **Only me** is a person's own Drive,
  **This space** one Drive shared by a space's groups, **The server** one Drive offered to several spaces.

### 8. Give the rights

In [Spaces & accounts](spaces-and-accounts.md), the **Administrators** group of each space already has what it needs.
For other groups:

- `connections.own` lets a group's members connect their own Drive (**Only me**).
- `connections.use` lets them see and open the connections they are given (a space's or the server's).

The rights are described in [rights](../reference/rights.md).

## Part 3: connect an account

### 9. Add the connection

Choose where to add it:

- **Your own Drive**: **My account › Connections › Add**.
- **A Drive for the space, or for the server**: **Administration › Connections**, then **Add for this space** or **Add
  for the server**. Or click **Step by step** to use the [Add a connection wizard](wizards.md#add-a-connection),
  which also gives the connection to the space's groups.

In the form:

- **Kind**: **Google Drive**.
- **Name**: as people will see it in the sidebar (`Family Drive`).
- **Folder**: what the connection opens on. Leave it empty to show all of the account's Drive: **My Drive** and
  **Shared drives** at the top. Type `My Drive/Photos` to show only that folder, or `Shared drives/Team` for one
  shared drive.
- **How to sign in**: **Sign in at the provider and come back here** (the only way for Google Drive).

Click **Connect**.

### 10. Allow SFE at Google

The browser goes to Google:

1. Choose the Google account whose Drive you connect.
2. If the app isn't verified, Google warns "Google hasn't verified this app": click **Advanced**, then **Go to …**.
3. Google lists what SFE asks for ("See, edit, create and delete all of your Google Drive files"): **Continue** or
   **Allow**.

The browser comes back to SFE, which says **Connection added.** The connection's row shows the Google account's e-mail
address. A sign-in started in SFE lasts 10 minutes and works once.

### 11. Give it to the groups (space and server connections)

A connection for a space or for the server is used by nobody until it is given to them. Click **Manage**, then:

- **Groups of this space**: for each group, **Reads it** or **Reads and changes it** (**Doesn't see it** by default).
- For a server connection, **Spaces it is offered to**, then each space's administrators give it to their groups.

The wizard of step 9 does this before the sign-in.

### 12. Open it

The connection is listed in the sidebar under **Connections**. Click it to browse it: see
[browsing a connection](connections.md#browsing-a-connection), and
[between the library and a connection](connections.md#between-the-library-and-a-connection) for copying and moving
files.

## When something goes wrong

| What you see | Why, and what to do |
|---|---|
| Google says **Error 400: redirect_uri_mismatch** | The return address in the OAuth client (step 5) isn't exactly SFE's. Copy it again from the **Google Drive** tab, opened through the address people use, and paste it unchanged. |
| Google says **Access blocked: … has not completed the Google verification process** | The app is in **Testing** and the account isn't a test user: add it under **Audience** (step 4), or publish the app. |
| Back in SFE: **Could not connect: the storage didn't give access.** | **Cancel** was clicked at Google, or the access wasn't allowed. Add the connection again. |
| **Google Drive** isn't among the kinds | Its client secret isn't set (step 6), or **Kinds allowed** leaves it out (step 7). The add-a-connection wizard never offers it while its secret is missing. |
| **Test** says Google refused the client ID or secret | One of them is wrong, or the secret was replaced at Google. Type both again. |
| The connection shows **Sign in again** after a week | The app is still in **Testing** (step 4): publish it, then **Sign in again**. Removing SFE's access from the Google account (`myaccount.google.com`, **Security**, third-party connections) does the same. |
| A Google Doc, Sheet or Slides file can't be opened | Google's own documents have no file to download yet. They are listed, and zips list them in `SFE - left out.txt`. |
| A folder renamed at Google still opens under its old name | SFE remembers folders for two minutes. Wait, then open it again. |

## Thumbnails and changes made in Google Drive

- Pictures, videos, PDFs and Google's own documents show the thumbnail Google Drive makes for them, and pictures and
  videos their size and a video its length, as Google Drive tells them. A file Google Drive has none for shows its
  type's icon.
- Once the space's index has listed the connection, it follows what changes in Google Drive itself (its website, its
  apps, other people in a shared drive) instead of listing everything again: a folder renamed or moved there takes
  its files and their tags with it, a folder moved in from elsewhere is listed, what goes to Google Drive's trash or
  leaves the connection's folder leaves the index. A shared drive added, removed or renamed (for a connection showing
  every shared drive) lists the connection again once.

## What a Google Drive connection doesn't do yet

- Opening or downloading Google's own documents (Docs, Sheets, Slides).
