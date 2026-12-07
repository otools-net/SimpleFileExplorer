# Activity

The Activity page shows what people do with the files of your space: which files were added, moved, copied, renamed,
deleted, put back from the trash or tagged, who did it and when. The newest events come first.

![The Activity page of the whole space](../images/activity.png)

To see the activity, your account needs the right **See the activity** (`activity.view`). The Administrators and
Users groups have it. Visitors and guest accounts don't have it, because the activity shows the names of the space's
accounts.

## Opening the Activity page

Open the **⋮** menu and choose **Activity**. When a folder is listed, the page shows the activity of that folder and
of the folders inside it. To see the whole space, click **Show the whole space** at the top of the page.

On a phone, the page shows the same lines, one under the other.

![The activity of the Inbox folder on a phone](../images/phone-activity.png)

Each line says what happened, in a sentence such as "Ana added 120 files to Photos/2026." Under the sentence, SFE
shows when it happened and the folder where it happened. Click the folder to open it. When the line is about one
file, click the file's name to open it in the viewer. When the line is about several files, the first few names are
listed under it, and each name opens its file.

To see only some kinds of events, choose them in **Show**: everything, files that were added and copied, files that
were moved and renamed, files that were deleted and put back, or tags that were given. When there are more lines than
the page shows, click **Show more** at the end of the page.

## What the activity keeps

SFE keeps a line when someone:

- uploads a file, makes a new file or folder, writes a new file through the [network drive](network-drive.md), or
  extracts an archive;
- moves, copies or renames files or folders;
- deletes files or folders, to the trash or for good, or puts them back from the trash;
- gives a tag to files.

SFE also keeps a line when a scan finds new files in a folder: such a line says "A scan found 12 new files in
Photos/2026." Files that SFE indexes after its own work, such as the files of a copied folder, don't make a second
line.

When the same person does the same thing in the same folder several times within ten minutes, SFE groups the events
into one line. For example, when Ana uploads 120 photos into Photos/2026, the page shows "Ana added 120 files to
Photos/2026." instead of 120 lines.

Descriptions, ratings, favourites and collections are not part of the activity.

## Who sees what

Each person sees only the lines of the folders that they can see. If a folder rule hides a folder from you, you don't
see what happened in it, and you don't see the folders it hides in the lines of other folders. When files are moved
from a folder that you can't see, the line doesn't say where they came from.

The activity is not the server log. Administrators find the server's own events in **Administration › Logs**.

## The Recently added card

The [dashboard](browsing.md#dashboard) has a card named **Recently added**. It shows the latest files that were
added or copied in the folders that you can see. Click **Show all** to open the Activity page with these events only.

## How long the activity is kept

SFE keeps the activity of a space for 90 days, and at most 50,000 lines. Space administrators can change the number
of days in **Administration › File management › Settings**, under **Activity**. With 0 days, SFE keeps the lines
until the space has 50,000 lines, and then removes the oldest ones first.

To stop keeping the activity, turn off **Keep the activity** there. SFE then stops adding lines, and the lines that it
kept go away with age.

When a folder is renamed or moved in SFE, its lines follow it, so they still open the folder in its new place.
