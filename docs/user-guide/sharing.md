# Sharing with people who have no account

A share link lets a person who has no account in SFE see a file, a folder or a set of files that you chose. This
page describes what that person sees when they open the link.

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
