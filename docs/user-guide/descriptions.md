# Descriptions

A file can have a description: a few lines of text that say what the file is, who is in a photo, or where it was
taken. A file has one description, and everyone in your space who can see the file can read it. When someone changes
the description, everyone sees the new text.

![A photo's description in the details panel](../images/description-panel.png)

To write descriptions, your account needs the right **Describe files** (`files.describe`). The Administrators and
Users groups have it. Visitors and guest accounts can read descriptions, but they can't write them. Folder rules
apply: you can read the description of a file only if you can see the file.

## Writing a description

On a computer, open the [details panel](browsing.md#details-panel) with the **ⓘ** button or the **I** key, and select
the file. On a phone, open the file's **Properties** from its **⋮** menu, in the listing or in the viewer. Then:

1. Click **Add a description**, or **Edit** when the file already has one.
2. Type the text. You can use Markdown, such as `**bold**`, `*italics*`, lists and links.
3. Click **Save**, or press **Ctrl+Enter**. To stop without saving, click **Cancel** or press **Esc**.

A description can hold up to 10,000 characters. Under the text, SFE shows who wrote the description last and when.

To remove a description, click **Edit**, then **Remove**, and save the empty text.

## Reading a description in the viewer

When a file has a description, the viewer shows it in a strip under the picture, the video or the document. The strip
takes its own room at the bottom of the screen, so it never covers the media. At first, the strip shows only the
first line of the description. Click **Description** to open the whole text, and click it again to fold it. The viewer
remembers your choice in this browser for the next files.

![A description under the viewer](../images/description-viewer.png)

## What a description can show

SFE shows a description as it shows a Markdown file ([Markdown](text-files.md#markdown)), with fewer things:

- Text written as HTML is shown as text, not as a page element.
- A link to another site opens in a new tab. A link to a file or a folder of the library also opens in a new tab, so
  the page that you are on stays where it is. A link is read from the folder of the described file.
- A picture of the library shows in the description. A picture of another site never loads: SFE shows its name and
  the site's address instead, so that reading a description never contacts another site.

## When the file moves or goes

The description stays with the file when you rename it or move it in SFE. When a scan finds that a file has moved
outside SFE, the description follows the file, as its tags do
([Moved files](../administration/duplicates-and-moves.md#moved-files)). A file in the trash keeps its description,
and gets it back when you restore it. When a file is deleted for good, its description is deleted with it.

When you remove a duplicate, the copy that you keep takes the description of the copy that you remove, but only if
it has no description of its own.

The files of connections can't have descriptions.

## Finding files by their description

These search terms find files by their description ([Search syntax](../reference/search-syntax.md#descriptions)):

- `desc:beach` finds the files whose description contains "beach", without case.
- `desc:"by the sea"` finds the files whose description contains these words together.
- `desc:yes` finds the files that have a description, and `desc:no` the files that don't.
- A `-` before the term finds the other files: `-desc:beach` also finds the files without a description.
