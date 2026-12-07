# Backing up a phone

A phone app can copy the photos and videos of the camera to SFE by itself, through SFE's
[network drive](network-drive.md). This page shows how to set up PhotoSync and FolderSync for that, and what to
expect afterwards. To send a few files by hand instead, you can
[share them to SFE](phones.md#share-files-to-sfe-from-an-android-phone) or upload them in the browser.

PhotoSync, FolderSync and Möbius Sync have not been tried with SFE yet. The steps below follow what the makers of
these apps publish, so the names of menus and buttons can be different in your version of the app. The
[network drive page](network-drive.md#which-apps-have-been-tried-with-sfe) lists the apps that have been tried.

## Before you start

- An administrator must turn on the network drive in the space, and give you the right to use it. See
  [Turn on the network drive](network-drive.md#turn-on-the-network-drive-administrators).
- Your account needs the rights to upload files and to create folders, in the folder where the photos will go.
  Folder rules can allow this in one folder only, for example your own folder.
- Make an access token for the phone, as [Make an access token for your device](network-drive.md#make-an-access-token-for-your-device)
  shows. In **What it is for**, choose **A network drive (WebDAV) that reads and changes files**. Name the token after
  the phone, so that you can revoke it alone if you lose the phone.
- Choose the folder where the photos will go. Your [home folder](browsing.md#home-folder) is a good choice, for example
  `Homes/ann/Camera`. The app needs the path of this folder from the top of the library. The app creates the folder
  if it isn't there yet.

Each app asks for the same details:

| The app asks for | What to type |
|---|---|
| Server, address or URL | The address of the network drive, for example `https://files.example.com/dav/family/` |
| User name or login | Your sign-in name |
| Password | The token |
| Folder, directory or path | The folder for the photos, for example `Homes/ann/Camera` |

Use https when SFE is on the internet. Over plain http, anyone on the way can read the token.

## PhotoSync (Android and iPhone)

1. In PhotoSync, open the settings, then **Configure**, and choose **WebDAV**.
2. Type the server's name, your user name and the token. If PhotoSync asks for the path and the port separately,
   type `/dav/family/` as the path, and turn on SSL (https) with the port `443` when SFE is on the internet.
3. Choose the folder for the photos, then save.
4. Turn on **Autotransfer** with WebDAV as its target, so that PhotoSync sends new photos by itself. Otherwise, select
   photos in PhotoSync and send them to WebDAV by hand.

PhotoSync remembers which photos it has already sent, and sends only the new ones.

## FolderSync (Android)

1. In FolderSync, add an account of the type **WebDAV**.
2. In the server address, type the address of the network drive, for example `https://files.example.com/dav/family/`.
   Type your user name, and the token as the password. Test the account, then save it.
3. Add a folder pair. Choose the account, the phone's camera folder (usually `DCIM/Camera`) as the local folder, and
   the folder for the photos as the remote folder.
4. Choose a sync to the remote folder (one way, from the phone to SFE), and a schedule.

Don't turn on the options that delete files, unless you want them. An option that deletes the phone's files after
the copy frees space on the phone, but SFE then holds the only copy.

## Möbius Sync (iPhone)

Möbius Sync is an app for Syncthing, not for WebDAV, so it can't use SFE's network drive. If you already use
Syncthing, you can run Syncthing on the server, and choose a folder inside the library as its folder. SFE then finds
the new photos as it finds any file that is added to the library outside SFE (see [Scanning](scanning.md)).

## What to expect

- **The copy goes one way.** When you delete a photo on the phone, SFE keeps its copy. When you delete a photo in
  SFE, the phone keeps it. Only a two-way sync of the app deletes on both sides, and only if you choose it.
- **A file sent again with the same name replaces the copy in SFE.** SFE keeps what the file was before as a
  previous version in the trash.
- **The rights and folder rules of your account apply.** The app can't do more than you can do in the browser. If an
  administrator takes away a right, or you revoke the token, the app stops at its next request.
- **The photos are indexed at once.** They appear in the browser, in search and in the timeline, with the details
  that SFE reads from them.
- **Names that start with a dot are listed.** Some apps leave files such as `.nomedia` or files of their own in the
  folder. SFE shows them on the network drive, so that the app finds them again. In the browser, they are hidden if
  the space hides hidden items.
- **A scan can slow down the copy.** During a scan, SFE can ask the app to try again a minute later. The apps do that
  by themselves.
