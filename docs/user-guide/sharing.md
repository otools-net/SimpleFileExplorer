# Sharing with people who have no account

A share link lets a person who has no account in SFE see a file, a folder or a set of files that you chose. A link
can also [receive files](#receiving-files): the person then sends files into one of your folders, without seeing what
is there. This page describes how you make and manage these links, and what the person sees when they open one.

## Making a share link

You can make a share link only when an administrator has [turned on public links](#turning-public-links-on) for your
space, and when your group has the right **Share with people without an account** (`files.share`). Without them, SFE doesn't show **Share…** at
all. Public links work only when SFE is in External mode, because in Local mode SFE answers its own computer only.

You can share:

- **A file or a folder.** Right-click it and choose **Share…**. On a phone, tap its **⋮** button and choose
  **Share…**.
- **Several files and folders.** Select them, then choose **Share** in the selection bar's **⋯**, or right-click one of them
  and choose **Share…**. The link gives the selected items in the order of the listing.
- **The folder that you are in.** Right-click an empty place of the listing and choose **Share this folder…**. You
  can't share the top of the library.
- **The results of a search.** Right-click an empty place of the results and choose **Share the results…**. A
  [saved search](search.md#saving-a-search) in the quick links has the same entry in its menu. The link gives the
  files that the search finds at that moment. Files that the search finds later aren't added.
- **One of your collections.** Open the collection and click **Share…** in its heading. The link gives the
  collection's files in its order, as they are when someone opens the link: files that you add later appear, and
  files that you take out disappear. Only the person who made a collection can share it this way. See
  [A link to a collection](collections.md#a-link-to-a-collection).

A folder rule can keep you from sharing some folders. Their **Share…** entry is then greyed out, and its hint says
why.

![The share dialog](../images/share-dialog.png)

The dialog asks for the options of the link:

| Option | What it does |
|---|---|
| **Title** | People who open the link see this title. If you leave it empty, they see the name of what you share. |
| **The link stops working** | The link stops working after 1, 7 or 30 days, on a date that you choose, or never. SFE proposes 30 days. If your space sets a longest life for links, you can only choose an end within it. |
| **Password** | People who open the link must type this password first. It needs at least 8 characters. Some spaces require a password on every link. |
| **Let them download the files** | Without downloads, people can only view the files. They can still keep what their browser shows, for example with a screenshot. |
| **Limit the number of downloads** | The link allows this many downloads. After that, people can still view the files. |
| **Show the folders inside** | For a folder, people can open the folders in it. Without this option, they see only the files of the shared folder. |

Click **Make the link**. The dialog then shows the address of the link, with **Copy** and a QR code that a phone's
camera can open. Send the address to the people who should see the files. If the link has a password, give them the
password separately, for example in another message.

![A link ready to send](../images/share-link-ready.png)

Anyone who has the address can open the link, and its password if it has one. Send it only to people that you trust
with these files.

## Receiving files

A link can also work the other way: people who have it send files into one of your folders. For example, guests of a
wedding can send you their photos. They don't need an account, and they can't see the files that are already in the
folder, not even their names.

To make such a link, right-click a folder, choose **Share…**, and turn on **Guests can only send files**. You need the
right to upload files into that folder, as well as the right to share. The dialog then asks for the sizes that the
link accepts:

| Option | What it does |
|---|---|
| **The link can receive in all (MB)** | When the files that people sent reach this total, the link takes no more files. SFE proposes 1 GB. Your space can set a highest total. |
| **Limit the size of each file (MB)** | A file larger than this is refused. Without this option, only the total limits a file, together with the largest upload that the space allows. |

The title, the end and the password work as for any link. The downloads and the folders inside don't apply, because
the people who open the link see nothing of the folder.

![The share dialog of a link that receives files](../images/share-dialog-drop.png)

When someone opens the link, they see its title and a place where they drop files or choose them from their device.
SFE sends the files one by one and shows how far each one is. A folder that they drop is not kept: SFE sends its files
by their own names.

![A link that receives files, as a person without an account sees it](../images/share-drop-page.png)

- **A file never replaces another.** If a file of the same name is already in the folder, SFE keeps both and gives the
  new file another name, such as `photo (2).jpg`. The person who sends the file isn't told, so the link never shows
  which names the folder holds.
- **Files that are not sent completely stay invisible.** SFE keeps the part of a file that has arrived in its own work
  folder, not in your folder. The file appears in your folder only when it is complete. If the person stops, SFE
  removes the part after a while (48 hours by default), and its room on the link is free again.
- **The total counts the files that are being sent**, at their full size, so files sent at the same time can't pass
  it.
- **You are told when files arrive.** SFE shows a notification in the library, one for each link, with how many
  files arrived since you were last told and a button that opens the folder. If the library isn't open, you are told
  the next time you open it.
- **The link stops taking files** when it ends or expires, when public links are turned off, and when you can no
  longer upload into the folder or share it.

In **My account › Share links**, the line of such a link says how many files it received, their size, and the total
that it allows.

## Managing your links

**My account › Share links** lists the links that you made, the newest first. For each link, the list shows what it
gives, whether it still works, how many times people opened it, and how many downloads they made.

![Your public links in My account](../images/account-public-links.png)

- **Copy link** copies the address again.
- **Change…** opens the options of the link. You can change its title, its end, its password and its downloads. **Give
  the link a new address** makes a new address for the link, and the old address stops working. The options and the
  counts stay.
- **End** stops the link at once. People who open it see that there is nothing to show. You can't start an ended link
  again: make a new one instead.

A link also ends by itself when it expires, and when the file or folder that it shares is deleted or can't be found
any more. A link that has ended stays in the list for 30 days.

A link is **paused** while public links are off in your space. It works again when they are back on, unless it has
expired meanwhile. A link also stops working if you lose the right to see or to share what it gives, because a link
never shows more than you can see yourself.

Administrators of the space see every link of the space and can end any of them, in
[Administration › Spaces & accounts › Public links](../administration/spaces-and-accounts.md#public-links).

## Opening a shared link

A share link looks like `https://your-server/share#…`. The person who receives it opens it in any browser, on a
computer or on a phone. They don't need to sign in, and they don't see anything else of SFE: no other folders, no
search, no menus.

![A shared folder, as a person without an account sees it](../images/share-page.png)

### The password

If the owner of the link gave it a password, the page asks for the password first. Type the password that the person
who shared the files gave you, then click **Open**. If the password is wrong, the page says so, and you can try
again. After too many wrong passwords, your network has to wait a few minutes before it can try again.

![The page that asks for the password of a link](../images/share-password.png)

The page keeps the link open for 12 hours. After that time, it opens the link again by itself, for example when a
picture or a video doesn't load any more. If the link has a password, the page asks for it again.

### The shared files

The page shows the title of the share and the files that it gives:

- A shared folder shows its folders and its files. If the owner lets you see the folders inside it, click a folder
  to open it. The path above the files leads back to the folders that you came from.
- A set of chosen files shows them in the order that the owner chose.
- A collection shows its name and its files in the collection's order, as the collection is when you open the link.
  You see the names of the files, but not the folders that they are in.
- A single shared file opens in the viewer at once.

The two buttons at the top right show the files as tiles with their pictures, or as a list with their sizes and
dates. The browser remembers your choice.

Click a picture, a video, an audio file, a text file or a document to see it full screen. The page shows PDF files,
Markdown files, tables (CSV), JSON files and EPUB books, as the [text viewer](text-files.md) does. The arrows, a swipe
on a phone or the mouse wheel show the previous or the next file, and **Esc** or **×** closes the viewer. You can see
a picture at its actual size with a click or with two fingers, as in [the viewer](viewer.md). The page can't show
archives, Flash files and subtitle files, so you can only download them, if the owner allows downloads.

![A shared folder on a phone](../images/share-page-phone.png)

### Downloads

The owner of the link decides whether you may download the files:

- If downloads are allowed, the viewer and the list have a download button for each file, and **Download all**
  saves every file of the share, or of the folder that you opened, as one zip file. **Download all** stays at the
  bottom of the screen while you scroll.
- If the owner set a limit, the page says how many downloads the link still allows. When the limit is reached, you
  can still view the files, but you can't download them any more.
- If downloads are not allowed, the page says so, and you can only view the files. The viewer still shows every
  file that it can show, documents and books too.

Only a download counts towards the limit: a file saved with a download button, or a zip file saved with
**Download all**. Opening a file in the viewer doesn't count, whatever kind of file it is.

### When the link doesn't work

If the page says that there is nothing to show at the link, the link may have ended, or its owner may have stopped
sharing it. The page gives no other reason. Ask the person who sent you the link for a new one.

Keep in mind that whoever has the link, and its password, can open it. "View only" doesn't stop a person from
keeping what their browser shows, for example with a screenshot.

## Turning public links on

Public links are off in every new space. An administrator who has the right **Manage public shares**
(`shares.manage`) turns them on in **Administration › Spaces & accounts › Public link settings**: tick **Let
accounts make public links**, then click **Save**. The groups that have the right **Share with people without an
account** then see **Share…** in their menus. By default, these are the Administrators and Users groups.

![The settings of public links](../images/admin-share-settings.png)

The same page can set the longest life of a link, require a password on every link, and limit how many files and
folders one link can give. These limits apply when someone makes or changes a link. All the settings are described
in [Public link settings](../administration/spaces-and-accounts.md#public-link-settings).

Before you turn public links on, think about who receives them. A public link shows your files to people who have no
account, and it works for anyone who has it. If SFE is on the internet, use https only, because over plain http the
address of a link, its password and the shared files cross the network in clear
([Putting SFE on the internet](../administration/internet.md)). Public links work only when SFE is in External mode.

When an administrator turns public links off again, every link of the space is paused. The links work again when
public links are back on, unless they have ended meanwhile.
