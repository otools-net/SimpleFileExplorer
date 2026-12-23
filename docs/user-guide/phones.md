# Phones and the installed app

You can install SFE on a phone, a tablet or a computer. SFE then opens in its own window, with its own icon on the
home screen or in the list of apps, and without the bars of the browser. On an Android phone, the installed app can
also receive photos and other files that you share from another app.

To copy the photos of a phone's camera to SFE by themselves, see [Backing up a phone](phone-backup.md).

## Install SFE

On an Android phone, and in Chrome or Edge on a computer, open the ⋮ menu and choose **Install SFE**. The entry is
there when the browser offers to install SFE. Confirm in the browser's window, and SFE gets its icon.

<img src="../images/phone-install.png" alt="Install SFE in the ⋮ menu on a phone" width="300">

The browser offers to install SFE only when the server is opened over https, or on the computer that runs it
(`localhost`). If the entry isn't in the menu, your browser may already have SFE installed, or it may not install web
apps at all. Some browsers also offer **Install** or **Add to home screen** in their own menu.

## Add SFE to the home screen of an iPhone

Safari on an iPhone or an iPad has no install offer that SFE can show. In SFE, **Install SFE** in the ⋮ menu opens
this page. To add SFE to the home screen:

1. Open SFE in Safari.
2. Tap the Share button (the square with an arrow pointing up).
3. Choose **Add to Home Screen**, then tap **Add**.

SFE then opens from its icon in its own window.

## What the installed app keeps on your device

The installed app keeps its own files on the device: its page, scripts, styles, fonts and icons. That is why SFE
opens even when the server can't be reached, and then says that it can't reach the server.

The app never keeps your files, their thumbnails, the help, the pages that you share with others, or any other answer
of the server. Those always come from the server, with the rights of the account that is signed in. On a computer that
other people use, signing out leaves nothing of yours on it.

When the server is upgraded, the next time that you open SFE or reload the page, the new version loads at once. If the
upgrade needs the update page, the update page shows.

## Share files to SFE from an Android phone

When SFE is installed on an Android phone, it appears in the phone's share sheet. To upload photos from the gallery,
or files from any other app:

1. In the gallery or the other app, select the photos or files and tap **Share**.
2. Choose **SFE** in the list of apps.
3. SFE opens the page **Upload shared files**. It starts in your home folder, if you have one. Open the folder where
   the files should go, then choose **Upload here**.

<img src="../images/phone-received.png" alt="The page Upload shared files on a phone: the files and the folder picker" width="300">

The folder opens and shows how the upload goes. The files are uploaded in the same way as files that you
[upload](managing-files.md#upload) into that folder: you need the right to upload files there, and SFE asks what to
do with names that are already taken.

- If you aren't signed in, SFE asks you to sign in first. The shared files wait on the phone until you are signed
  in, then the page opens again.
- If your account can't upload files, the page says so. An administrator can give you the right to upload files.
  **Discard** forgets the shared files.
- Signing out forgets the shared files that weren't uploaded.
- Sharing again replaces the files that are still waiting.

iPhones and iPads don't let a web app receive files from the share sheet. On those, open a folder in SFE and use its
**+ New** button, then **Upload files…**, to pick the photos instead.
