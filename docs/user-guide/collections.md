# Collections

A collection is an album: a list of files that you choose from anywhere in the library, in an order that you choose.
The files stay where they are. A collection only remembers which files it holds and in what order, so the same photo
can be in a folder and in several collections at once.

![A collection of photos from two folders](../images/collection-page.png)

Each collection belongs to the account that made it. Only that account can add files to it, change its order,
rename it or delete it. A collection is private when you make it: only you see it. You can share it with everyone in
your space, and then they can open it, but they can't change it.

To make collections, your account needs the right **Make collections** (`collections.edit`). The Administrators and
Users groups have it. Visitors and guest accounts can open the collections that are shared with the space, but they
can't make their own.

## Making a collection and adding files

1. In a folder or in the results of a search, right-click a file, or tap its **⋮** button on a phone.
2. Choose **Add to collection…**.
3. Choose one of your collections in the list. To make a new collection, type its name under **New collection** and
   click **Make it and add**.

![The Add to collection dialog](../images/collection-add.png)

To add several files at once, select them, then click **Collection…** in the selection bar at the bottom of the page.
On a narrow screen, the button may be in the bar's **⋯** menu.

You can also make an empty collection with the **+** button next to **Collections** in the sidebar.

A file that is already in the collection stays where it is: it is not added a second time. Folders can't go into a
collection, only files. A collection can hold up to 10,000 files, and each account can have up to 500 collections in
a space.

## Opening a collection

The sidebar lists your own collections under **Collections**, then the collections that the other people of your
space share. A small mark shows which ones are shared. Click a collection to open its page.

The page shows the collection's files in its order, in the grid or the list, as a folder does. Click a file to open it
in the [viewer](viewer.md), which goes through the files in the collection's order. The heading shows the cover, the
name, how many files you see, and who sees the collection.

Each person sees only the files that they may see. If folder rules hide a folder from someone, the files of that
folder are not shown to them in a collection, and they are not counted either. So two people can see a different
number of files in the same shared collection.

## Changing the order

On a computer, drag a file onto another file of the collection: it goes before that file. If several files are
selected, they move together and keep their order.

On a phone, or with the keyboard, open a file's menu and choose **Move up** or **Move down**. The file changes places
with the file before it or after it. With several files selected, the menu moves all of them together.

## The cover

A collection shows its first file as its picture, unless you choose another one. To choose it, open the menu of one of
the collection's files and choose **Use as cover**. If someone can't see the file that you chose, they see the first
file that they can see instead.

## Taking files out

To take files out of a collection, open a file's menu, or select several files, and choose **Remove from
collection**. The files stay in the library; only the collection forgets them.

## Renaming, sharing and deleting

The buttons at the right of the collection's heading are for its owner:

- The pen renames the collection.
- The people button shares the collection with everyone in your space. When it is lit, the collection is shared;
  click it again to make the collection private.
- The bin deletes the collection, after asking. The files stay in the library.

## When files move or disappear

A collection follows its files:

- If you rename or move a file in SFE, it stays in its collections.
- If a file is moved outside SFE, the next scan finds it in its new place and puts it back in its collections, at the
  same place in the order. This works as it does for [tags](tags.md): SFE remembers the missing file until it finds
  it again, or until an administrator forgets it in
  [Moved files](../administration/duplicates-and-moves.md#moved-files).
- If you delete a file, it leaves its collections. Restoring it from the trash doesn't put it back.
- When you remove a duplicate, the copy that you keep takes the removed copy's place in its collections.
- When an account is deleted, its collections are deleted too.

## For programs

The API's routes are under `api/v1/collections`: listing, making, renaming and sharing collections, choosing the
cover, and adding, moving and removing files. A page of a collection's files has the same shape as a page of search
results. The [API reference](../reference/api.md) describes them.
