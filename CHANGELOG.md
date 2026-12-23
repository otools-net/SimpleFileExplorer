# Changelog

What each version of SFE added or fixed. What an upgrade changes for an existing install (database, settings, first
scan) is in [docs/upgrading.md](docs/upgrading.md).

## Unreleased

### Added

- **A new folder while you move or copy**: the folder picker of **Move to…** and **Copy to…** has a **New folder**
  button under the list of folders. It makes a folder in the folder that the picker shows, then opens the new folder,
  so that **Move here** or **Copy here** puts the items into it. The button shows only in folders where you may
  create folders, in the library and in connections. See
  [Move and copy](docs/user-guide/managing-files.md#move-and-copy).

### Fixed

- **Updating from 2.0.0 while you were still signed in**: if your browser was still signed in to SFE 2.0.0, the
  update page showed an error and the update couldn't start. This happened because SFE looked for your passkeys
  before the update had made the place where it keeps them. The update page now works whether you are signed in or
  not.

## 2.1.0-rc.1

### Added

- **Branding**: on the new page **Administration › Interface › Branding**, a server administrator can give the
  server a name, a logo, an accent colour and a picture behind the sign-in page. The name replaces SFE in the top bar,
  on the sign-in page and in the browser's tab, and the logo replaces SFE's folder. If the accent colour doesn't stand
  out enough on the dark or the light theme, SFE uses a lighter or darker shade of it there, and the page's preview
  says so. Every page shows the colour from its first moment. Logos and pictures can be PNG, JPEG or WebP pictures;
  SVG pictures aren't accepted. See [Branding](docs/administration/interface.md#branding). For programs that use the
  API, the settings `branding.name` and `branding.accent` and the routes under `api/v1/branding` are new.
- **S3-compatible storage as a connection**: a connection can now show a bucket of Amazon S3, Backblaze B2, Wasabi,
  MinIO, Garage or another storage that speaks the S3 API. You type the address of the service, its region, the
  bucket and an access key, and nothing has to be set up on the server first. You can browse, play videos with
  seeking, upload (large files are sent in parts), rename, move, copy and delete. Because S3 has no real folders, SFE
  renames, moves or copies folders of up to 1,000 files, and deletes folders of up to 10,000 files. SFE signs each
  request itself, so no new package is needed. See
  [S3-compatible storage](docs/administration/connections.md#s3-compatible-storage).
- **Filter a folder by name**: the new funnel button next to the sort list, or the key <kbd>F</kbd>, opens a box that
  shows only the items of the folder whose name contains the text that you type. Case and accents don't matter, and
  the box tells how many items match, for example "12 of 340 items". The filter acts on the whole folder, even a
  folder of thousands of items, and it ends when you open another folder or a search. For programs that use the API,
  `GET api/v1/browse` and `GET api/v1/connections/{id}/browse` take the new `nameFilter` parameter.
- **Comic reader**: comic books (`.cbz`, `.cb7`, `.cbr`, `.cbt`) open in the viewer as a reader. It shows one page
  at a time, two pages side by side as in a printed book, or all the pages one under the other. The pages can be as
  wide as the window, as tall as the window, or at their own size, and **Right to left** reads them as manga are read.
  The pages come in the order of their names, with numbers read as numbers, so `Page 2` comes before `Page 10`. You
  turn them with the arrow keys, Space, a click or a tap on the side of the page, a swipe or the mouse wheel, and SFE
  loads the next pages while you read. A comic book opens at the page where you stopped, as a PDF does, and it counts
  as read at its last page. In the listings, a comic book shows its first page as its picture (with ffmpeg). A folder
  of pictures can be read the same way with **Read as a comic** in its menu. Reading a comic book needs only the
  right to view files, as reading a book does. For programs that use the API, the routes
  `GET api/v1/files/comic/pages` and `GET api/v1/files/comic/page/{archive}/{id}/{name}` are new.
- **Health checks for Docker and Kubernetes**: SFE answers at `/health/live` when it runs, and at `/health/ready` when
  it can also read its database. Anyone may ask, and the answer is one word (**Healthy**, **Degraded** or
  **Unhealthy**) that says nothing about the server. The Docker image now has a health check, so `docker ps` shows
  whether SFE is healthy. The new `--health` switch of SFE's program asks the SFE that runs on the same computer, and
  its exit code says whether SFE is ready. See [Health checks and metrics](docs/administration/monitoring.md).
- **Metrics for Prometheus**: when you turn it on with `Sfe:Metrics:Enabled`, the page `/metrics` gives the requests
  that SFE answered, the speed of scans, the work that waits in each space (thumbnails, trickplay frames, scans,
  connection syncs), the cache of the connections' files and the memory that SFE uses. The page is off by default.
  When it is on, only SFE's own computer may read it, unless you set a token (`Sfe:Metrics:Token`) that Prometheus
  sends. See [Health checks and metrics](docs/administration/monitoring.md#metrics-for-prometheus).
- **Markers and A-B loop in the video player**: the new **Markers** button opens a panel where you can mark the moment
  of a video where you are, with a name if you want. A marker can be yours alone, or for everyone who can see the
  video. The markers show as dots on the seek bar, and a click on one in the panel goes there. In the same panel,
  **Loop from A to B** plays one part of the video again and again. Markers stay with a video when you rename or move
  it, and go when it is deleted. The update adds a table to the index database and the right `files.markers`
  (**Mark moments in videos for everyone**), which the Administrators and Users groups get; your own markers need
  `account.playback`, as what you watched. For programs that use the API, the routes `GET`, `POST`, `PATCH` and
  `DELETE api/v1/videos/markers` are new.
- **Subtitles in the video player**: the **Audio and subtitles** button lists the subtitles of a video, and shows the
  ones that you choose on the video. These can be subtitles inside the video file, or a subtitle file beside the
  video with the same name (`Film.srt` or `Film.vtt` next to `Film.mkv`). The server takes subtitles out of a video
  with ffmpeg the first time that someone chooses them, and keeps them in its cache folder (`subtitles`, next to the
  trickplay frames) until the video changes. Subtitles that are pictures (DVD, Blu-ray) are not offered. For programs
  that use the API, the route `GET api/v1/videos/subtitles` is new: it gives a subtitle track of a video as WebVTT.
- **Sound tracks in the video player**: when a video has several sound tracks (two languages, a commentary), the new
  **Audio and subtitles** button lists them, and you can choose the one to hear. A browser plays only the sound track
  that the file marks as its default, so the player then plays the server's conversion of the video with the track
  that you chose. This is offered when the server can convert videos. For programs that use the API, `GET api/v1/streaming/play` takes the
  new `audio` parameter.
- **Chapters in the video player**: when a video of the library has chapters, the seek bar shows where each chapter
  starts, and the time above the bar names the chapter that you point at. The new **Chapters** button lists the
  chapters, and a click on one goes to its start. SFE reads the chapters with ffmpeg when a video is opened and keeps
  what it read in memory, so nothing is added to the database. For programs that use the API, the route
  `GET api/v1/videos/tracks` is new: it gives a video's chapters, its sound and subtitle tracks, and the subtitle
  files beside it.
- **Tile size**: a slider next to the layout buttons makes the tiles of the **Grid** and **Timeline** layouts, and the
  folder cards, smaller or larger. Your browser keeps the size that you choose. On a phone, the slider is in the
  **⋮** menu.
- **Rectangle selection**: with a mouse, you can select several items by drawing a rectangle around them. Press the
  button on an empty part of the listing and drag. The page scrolls when you reach the top or the bottom of the
  window. Hold **Shift** or **Ctrl** to add the items to the ones that are already selected, and press **Esc** to go
  back to the selection that you had.
- **Selecting a run on a phone**: press and hold an item until it is selected, then slide your finger to another
  item without lifting it. Every item between the two is selected. Near the top or the bottom of the screen, the page
  scrolls on its own.
- **Square tiles**: the **Grid** layout shows each picture whole, in rows of the same height. A new button next to
  the tile size slider shows every tile as a square instead, with the picture cropped to fill it. Your browser keeps
  this choice.
- **Audio thumbnails**: audio files now show their cover in the listings, the picture of the album that is saved in
  the file. A file without a cover shows a picture of its waveform instead. SFE makes these pictures with ffmpeg and
  keeps them with the other thumbnails. Without ffmpeg, audio files show their file icon as before.
- **Design files**: Photoshop documents (`.psd`, `.psb`), Illustrator files (`.ai`) and EPS files (`.eps`) now show
  a picture in the listings and in the viewer. For a Photoshop document, SFE shows the picture of the whole document
  that Photoshop saved, or its small preview when the document has no such picture. For Illustrator and EPS files,
  SFE shows the preview that their program saved in them. SVG drawings get a thumbnail in the listings when the
  server's ffmpeg can draw SVG, as the ffmpeg of the Docker image can. SFE removes scripts and links to other files
  and sites from a drawing before ffmpeg draws it. Nothing changes in the database or the settings.
- **Activity**: the new **Activity** page shows what is done to the files of a space: files that are uploaded, made,
  extracted or found by a scan, and items that are moved, copied, renamed, deleted, put back from the trash or
  tagged, with who did it and when. Open it from the **⋮** menu: it shows the folder that is listed and the folders
  inside it, or the whole space. SFE groups the events of the same kind that the same person makes in the same folder
  within ten minutes, so that "Ana added 120 files to Photos/2026." takes one line. Each line opens its folder, and
  its file names open the files. Each person sees only the lines of folders that they can see. The dashboard has a
  new card, **Recently added**, with the latest files that were added and copied. SFE keeps the lines for 90 days,
  and at most 50,000 lines per space. You can change the number of days, or turn the activity off, in
  **Administration › File management › Settings**, under **Activity**. The update adds a table to the index database
  and the right `activity.view` (**See the activity**), which the Administrators and Users groups get. For programs
  that use the API, the route `GET api/v1/activity` is new.
- **Descriptions**: a file can now have a description, written in Markdown, which everyone who can see the file can
  read. The details panel and the properties sheet show it with who wrote it and when, and you can write or change it
  there with **Add a description** or **Edit**. In the viewer, a file's description shows in a strip under the
  picture or the video, which you can open and fold; the strip takes its own room, so it never covers the media. The
  description stays with the file when you rename or move it, when a scan finds it in another place, and in the trash
  until you restore it. Links in a description open in a new tab, and pictures from other sites are never loaded. New
  search terms find files by their description: `desc:beach`, `desc:"by the sea"`, `desc:yes` and `desc:no`. The
  update adds three tables to the index database and the right `files.describe` (**Describe files**), which the
  Administrators and Users groups get. For programs that use the API, the routes `GET` and `PUT api/v1/file-notes` are
  new, listings and searches mark the files with a description with `described`, and the properties and details give
  it as `note`.
- **Storage used per home folder**: SFE now counts how much each account's home folder holds, from the sizes in the
  index. The count follows what SFE does: uploads, copies, moves, deletes, restores from the trash, the network drive
  and the editors. A scan counts again the home folders that it went over, so files that were added outside SFE count
  too. The trash doesn't count. Administrators see what each home folder holds with the new route
  `api/v1/access/quotas`, and an account sees its own with `api/v1/me/quota`. The update adds a table and a column to
  the accounts database.
- **Storage limits**: administrators can now limit how much each account's home folder may hold. A space has a
  default limit for every home folder, and an account can have its own limit, or no limit at all. Administrators set
  them on **Administration › Spaces & accounts › Accounts**, where each account shows what its home folder holds, and
  in the account editor. Inside a home folder with a limit, the sidebar's storage bar shows the limit instead of the
  disk. SFE counts what
  each home folder holds from the sizes in the index, and the count follows what SFE does: uploads, copies, moves,
  deletes, restores from the trash, the network drive and the editors. A scan counts again the home folders that it
  went over, so files that were added outside SFE count too. The trash doesn't count. When something doesn't fit,
  SFE refuses it and says how much room is left: an upload when it starts and at each part, a copy or a move into the
  home folder, an extraction, a zip, a transfer from a connection, a save in an editor, and a file sent through the
  network drive (with the status 507). Files that guests send through a drop link count against the home folder that
  they land in, and guests are only told that the folder is full. An account with a limit can't choose another home
  folder. The network drive's quota properties now tell the room that the limit leaves. The update adds a table and a
  column to the accounts database, and no account has a limit until an administrator sets one. For programs that use
  the API, the routes are `api/v1/access/quotas` and `api/v1/me/quota`.
- **Search suggestions**: while you type a word in the search box, SFE now suggests what can complete it. It
  suggests the names of the search terms, such as `taken:` or `artist:`, with a few words about each one, and the
  tags and the folders whose names start with the word. After a term's name, it suggests the values of the term:
  `type:video`, `fav:yes`, the artists and the extensions that the files in the library have. Use the arrow keys
  and Enter to pick a suggestion, or Tab to complete the word with the first one. On a phone, tap the suggestion. A
  folder that you pick opens instead of being searched. For programs that use the API, the route
  `api/v1/search/suggest` is new.
- **Filter panel**: the new **Filters** button in the search box opens a panel where you can build a search without
  typing its terms: the type of file, the date taken, the size, the resolution, the duration, the tags, the rating,
  your favourites, what you have watched or read, the camera and the music. The panel writes the usual terms into
  the search, and it reads them back when you open it again, so the words and the other terms of the search stay
  as they are. **Show counts** counts the files that the search finds by type, extension, year taken and tag, and a
  tap on a count keeps only those files. SFE counts only searches that find at most 10,000 files. On a phone, the
  panel opens as a sheet, and the syntax help opens from the panel. For programs that use the API, the route
  `api/v1/search/facets` is new.
- **Webhooks**: SFE can now tell other programs, such as Home Assistant, ntfy, Gotify or n8n, what happens in a
  space. A webhook is an address that SFE calls with a short JSON message when files are added, when a scan or a sync
  of a connection ends, or when a background task fails. Files that arrive together make one message, with how many
  they are and the paths of the first few. Each message is signed with the webhook's secret, as the Standard Webhooks
  specification describes, so the receiver can check that it comes from your server. If the receiver doesn't answer,
  SFE tries again later, up to 6 times over about 5 hours, and turns the webhook off after 15 failed attempts in a
  row. Space administrators manage webhooks on the new page **Administration › Background tasks › Webhooks**,
  where **Send test** sends a test message and the last messages show whether they arrived. SFE calls only the
  addresses that connections may reach: by default, not the server's own computer or its network. The update adds
  two tables to the accounts database, and gives the new right `webhooks.manage` to the Administrators group of each
  space. For programs that use the API, the routes are under `api/v1/webhooks`.
- **Collections (API)**: the index database can now keep collections, which are albums of files from anywhere in
  the library, in an order of their own. The update adds three tables to the index database and the right
  `collections.edit` (Make collections), which the Administrators and Users groups get. For programs that use the
  API, the routes under `api/v1/collections` are new.
- **Collections**: you can now gather files from anywhere in the library into collections, which are albums with
  an order of your own. Choose **Add to collection…** in a file's menu, or **Collection…** in the selection bar, to
  put files into one of your collections or into a new one. The sidebar lists your collections under
  **Collections**. A collection's page shows its files as a folder does, and the viewer goes through them in the
  collection's order. To change the order, drag a file onto another one, or use **Move up** and **Move down** in
  its menu on a phone. You can choose the file that the collection shows as its cover, rename the collection, and
  share it with everyone in your space. Only the person who made a collection can change it, and each person sees
  only the files that they may see. A file stays in its collections when you rename or move it, and when a scan
  finds it in another place. The update adds three tables to the index database and the right
  `collections.edit` (**Make collections**), which the Administrators and Users groups get. For programs that use
  the API, the routes under `api/v1/collections` are new.
- **A link to a collection**: you can now share one of your collections with people who have no account, as one
  public link. Click **Share…** at the top of the collection's page. People who open the link see the collection's
  name and its files in the collection's order, with the viewer, and they can download the files and a zip of the
  whole collection if the link allows downloads. They see the collection as it is when they open the link: files
  that you add later appear, and files that you take out disappear. They see only the files that you may see and
  share at that moment, and they never see the folders that the files are in. Only the person who made a collection
  can share it with a link, even when the collection is shared with the space. Deleting the collection ends its
  links. The lists of links show the collection's name. The update adds a column to the accounts database. For
  programs that use the API, `POST api/v1/me/shares` takes `collection`, links have the kind `collection`, and
  the guests' route `shared/{id}/items` pages a collection with `after`.
- **Music player**: a player at the bottom of the window now plays audio files one after another while you go on
  browsing other folders and pages. Start it with **Play the music in this folder** in the menu of a folder, add
  audio files with **Add to queue** or **Play after the current track**, or click **Keep playing while you browse**
  in the viewer. It has previous and next buttons, shuffle, repeat (the queue or one track) and a queue where you can
  play, move and remove tracks. The player reads a large folder a part at a time as the music plays. Your browser
  keeps the queue, so after a reload the player comes back paused where it was. New keys work on every page while it
  shows: Shift+P plays or pauses, < and > go to the previous or next track, and Shift+Q shows the queue.
- **Playlists**: `.m3u` and `.m3u8` playlists now open in the viewer as their list of tracks, ready to play in the
  music player. SFE finds the files from the playlist's folder, and also by their full paths when these point inside
  the library. It greys out the entries that it can't play, and never plays web addresses. **Save as a playlist…** in
  the queue writes an `.m3u8` file into a folder that you choose, as an upload. For programs that use the API,
  `GET files/playlist` reads a playlist with the file of each entry.
- **Music tags**: scans now read the tags of audio files: the title, the artist, the album and its artist, the track
  and disc numbers, the year and the genre. SFE reads them in MP3, FLAC, Ogg Vorbis, Opus, M4A, WAV and WMA files, with
  its own reader, and never changes them. The audio player shows the title, with the artist and the album under it,
  and so do the media controls of a phone's lock screen. The properties and the details panel of an audio file have a
  **Music** section. New search terms find songs by their tags: `artist:` (which also looks in the album's artist),
  `album:`, `genre:` and `year:`, for example `artist:"Nina Simone"` or `year:1990..1999`. A minus before them works
  as for the other terms. A search can be sorted by **Artist**. A new background task, **Read music tags**, reads the
  tags of the audio files that were indexed before, and starts by itself after the update. The update adds columns
  to the index database. For programs that use the API, each listed file has `music`, and the sort `artist` is new.
- **Office documents**: Word documents (`.docx`) now open in the viewer as their pages look. Your browser reads the
  document itself, and SFE removes from it anything that could run or load something from the internet. Word, Excel,
  PowerPoint and OpenDocument files (`.xlsx`, `.pptx`, `.odt`, `.ods`, `.odp` and others) show in the
  listings the small picture of their first page that their program saved in them, and the viewer shows this picture
  for the documents that it doesn't read itself. LibreOffice always saves this picture, and Word and Excel save it
  when you turn on **Save Thumbnail**. SFE needs ffmpeg for these thumbnails, as for photos, and it never reads more
  than 4 MB of the picture, so a damaged document can't make the server work hard.
- **Spreadsheets in the viewer**: Excel and OpenDocument spreadsheets (`.xlsx`, `.xlsm`, `.xlsb`, `.xls` and `.ods`)
  now open in the viewer. Each sheet shows as a table, and a tab for each sheet lets you go from one to another. SFE
  shows the values that the spreadsheet's program saved. It doesn't calculate the formulas, and it shows no pictures,
  charts or colours. A link in a cell opens in a new tab when it leads to a web page or an email address. Your browser
  reads the file itself, so nothing is sent to another site. SFE shows at most the first 1,000 rows and 100 columns
  of a sheet, and the first 50 sheets, and it says when it leaves some out. A spreadsheet larger than 20 MB isn't
  shown: download it instead. SFE reads spreadsheets with SheetJS Community Edition 0.20.3, which is under the
  Apache 2.0 licence.
- **3D models in the viewer**: glTF (`.gltf`, `.glb`), STL and OBJ models now open in the viewer. Drag a model to turn
  it, scroll or pinch to zoom, and drag with the right button or two fingers to move it. A button shows the whole
  model again. A `.gltf` model can use the files next to it, for its data and pictures: SFE loads them only from the
  model's folder, only when you are allowed to open them, and never from another site. A model larger than 64 MB
  isn't shown. SFE makes no thumbnails of 3D models. SFE draws the models with three.js 0.187.0, which is under the
  MIT licence.
- **Pairs and bursts shown as one tile**: a camera's RAW file and its JPEG (`IMG_0001.CR2` and `IMG_0001.JPG`), a
  Live Photo (a HEIC or JPEG picture and its `.mov` video) and the pictures of a phone's burst now show as one tile,
  with a mark that says how many files it stands for. When you rest the mouse on a Live Photo, or hold it with a
  finger, its video plays without sound. What you do to the tile is done to all its files: selecting, moving, copying,
  downloading, sharing, tagging, renaming and deleting. The item menu and the delete dialog name the files. In the
  viewer, the arrows step over a stack once, and a button for each file under the name shows that file. SFE finds
  the stacks from the names of the files that it has loaded, so nothing changes in the index. To see every file on
  its own, choose **Group pairs and bursts** in the menu of the listing. This choice is kept in each browser.
- **Reading progress and the Continue card**: SFE now remembers how far you read each PDF document and EPUB book, as
  it remembers how far you played a video, and each account keeps its own. A document opens at the page where you
  stopped, on any device where you sign in, and a book opens at the exact place. A PDF counts as read when you reach
  its last page, and a book when you reach the end of its last chapter. The tiles show a thin bar or a tick, the menu
  of a document has **Mark as read** and **Mark as unread**, and the search term `read:` is another name for
  `watched:`, so `read:no e:pdf` lists the PDFs that you haven't read yet. **Resume where I left off** › **No, start
  from the beginning** applies to documents too. The dashboard has a new card, **Continue**, with the videos, audio
  files and documents that you started and haven't finished, the latest first. Click one to go on from where you
  stopped. The update adds a column to the index database. For programs that use the API, `PUT api/v1/me/playback`
  takes a book's place, and `GET api/v1/me/playback/continue` lists what the account started.
- **Notifications of the picture tasks**: when **Picture fingerprints** or the search for similar pictures ends,
  its notification now says so in words, as the other background tasks do.
- **Similar pictures**: Administration › Duplicates & moves has a new page, **Similar pictures**. It lists pictures
  that look like other pictures but are different files: a copy made smaller, saved again at another quality or in
  another format, or with a little cut from its sides. SFE makes a fingerprint of each picture from its thumbnail, in
  a new background task, **Picture fingerprints**, which runs by itself after scans. **Compare now** groups the
  pictures whose fingerprints are alike, from 90 % by default (**Smallest likeness** in the settings). When
  **Allow deleting copies** is on, **Remove** moves a picture to the trash and gives its tags, favourites and rating
  to a picture of its group that you keep. The comparison doesn't compare every pair of pictures, so it stays quick
  on a library of millions of pictures. The right **Find similar videos and pictures** (`tracking.similar`) gives
  access to the page. For programs that use the API, `GET` and `POST api/v1/similar-pictures` list and compare, and
  `POST api/v1/similar-pictures/remove` removes a picture.
- **Links that receive files**: a share link to a folder can now work the other way, so that people without an
  account send you files, for example the photos of a wedding. In the share dialog, turn on **Guests can only send
  files**. The people who open the link see a place where they drop or choose files, with the progress of each file,
  but they can't see the files that are already in the folder, not even their names. A file never replaces another:
  when a name is taken, SFE keeps both. Each link has a total that it can receive (1 GB is proposed) and, if you
  want, a largest file. Files that are not sent completely stay out of the folder and are removed after a while. You
  need the right to upload into the folder, and the link stops taking files as soon as you lose it. When files
  arrive, the library shows one notification per link, with how many files came, and **My account › Share links**
  shows what each link received. A new setting, **Most that a link can receive** (`shares.maxDropMegabytes`, 10 GB
  by default), limits the total that a link can have. For programs that use the API, the guests' routes are
  `api/v1/shared/{id}/uploads`, and `POST api/v1/me/shares/received` takes the news of files that arrived. The
  accounts database gets a few new columns (migration `PublicShareDrops`).
- **Passkeys**: you can sign in with a passkey on your phone, your computer or a security key, without a name or
  a password. Add one under Administration › My account › Passkeys: type a name for it and your password, and the
  browser makes the passkey. Once you have a passkey, SFE also asks for it after your password, as a second step, in
  place of the code of an authenticator app or beside it. Passkeys need SFE to be opened with https at its public
  address, or at localhost on the server's own computer, and they are only for accounts that have a password in SFE.
  An administrator's reset of an account's second step also removes its passkeys. The accounts database gets a new
  table (migration `Passkeys`). For programs that use the API, the routes are `api/v1/me/passkeys`,
  `api/v1/session/passkey` and `api/v1/session/second-step/passkey`.
- **Single sign-on (OpenID Connect)**: people can sign in with an account of an OpenID Connect provider, such as
  Authentik, Authelia, Keycloak, Pocket ID, Zitadel or Google. A server administrator sets up the provider under
  Administration › System › Single sign-on. Single sign-on is off until an administrator turns it on. SFE can create
  an account at a person's first sign-in, or link the person to the one account that has the same confirmed e-mail
  address, but only when the provider says that the address is verified and the administrator allows it. Groups whose
  **Directory group** names a group of the provider follow the provider at each sign-in. The provider asks for its
  own second step, so SFE doesn't ask for its own. The password form stays on the sign-in page, and a server
  administrator can always sign in with a password. For programs that use the API, `GET api/v1/sso` tells where
  single sign-on stands, and `POST api/v1/sso/test` checks the provider.
- **HEIC photos and camera RAW files**: SFE now shows HEIC photos (`.heic`, `.heif`, `.hif`), as iPhones and many
  Android phones take them, and camera RAW files from Canon, Nikon, Sony, Fujifilm and Adobe DNG (`.cr2`, `.cr3`,
  `.nef`, `.arw`, `.dng`, `.raf`). They have thumbnails, and the viewer shows a JPEG that the server makes, because
  most browsers can't show these files. For a HEIC photo, ffmpeg decodes the picture, with its tiles put together and
  turned the way the phone recorded it, whatever the version of ffmpeg. For a RAW file, SFE shows the full-size JPEG
  preview that the camera stored in the file, without ffmpeg, and marks the file **RAW**. Scans read the size of
  these pictures from the files. SFE keeps the JPEGs in the thumbnail cache folder, up to 2 GB. For programs that use
  the API, `GET api/v1/pictures/{path}` gives the JPEG.
- **Resume and watched files**: SFE now remembers how far you played each video and audio file, and each account
  keeps its own. When you open a file again, it goes on from where you stopped, and a **Start over** button shows for
  a few seconds. In the player's menu, **Resume where I left off** lets you choose to go on without the button, or to
  always start from the beginning; this browser remembers your choice. A file that you started shows a thin bar along
  the bottom of its tile, and a file that you watched to the end shows a tick. A file counts as watched when you
  stopped it in its last 30 seconds or its last 5 % (whichever is longer). **Mark as watched** and **Mark as
  unwatched** are in the menu of a file and of a selection, and the search terms `watched:yes` and `watched:no` find
  them. This needs the new right `account.playback`, which the Administrators and Users groups get. For programs
  that use the API: `PUT api/v1/me/playback` and `PUT api/v1/me/playback/batch`, and `playback` on each listed file.
- **Proxy sign-in**: a reverse proxy that signs people in itself, such as Authelia or Authentik with nginx, Traefik or
  Caddy, can name the person in a request header, and SFE signs that person in. A server administrator sets it up
  under Administration › System › Proxy sign-in. It is off until an administrator turns it on, and SFE believes the
  header only from the proxies named in `Sfe:Security:TrustedProxies`, never from another address. The person's
  account must have the same name, unless SFE may create accounts. The header never signs in a server administrator.
  Groups follow a groups header, and the session follows the person whom the proxy names. Signing out can open the
  proxy's own sign-out page. The exposure check warns when no proxy is named or when a whole network is trusted. For
  programs that use the API, `GET api/v1/proxy-sign-in` tells where proxy sign-in stands.
- **Single sign-on with your provider**: a new help page shows what to set at Authentik, Authelia, Keycloak, Pocket
  ID, Zitadel and Google, and how to set up proxy sign-in with Authelia or Authentik behind nginx, Traefik or Caddy.
- **Details panel**: on a computer, a panel on the right of the listing shows the details of the selected item. To
  open or close it, click the new ⓘ button in the top bar, or press I or Alt+Enter. With one item selected, the panel
  shows a preview, the item's kind, size and dates, its photo details, how many previous versions it has and how many
  public links you made of it. You can add the file to your favourites, rate it, and add or remove its tags right in
  the panel. With several items selected, the panel says how many there are and how much space the files take up.
  With nothing selected, it shows the folder that you are in. The panel remembers whether it is open and how wide
  you made it, in this browser. On a phone, Alt+Enter still opens the properties. For programs that use the API,
  `GET api/v1/files/details` answers all of this in one request.
- **Install SFE as an app**: on Android, and in Chrome or Edge on a computer, choose **Install SFE** in the ⋮ menu
  when the browser offers it. SFE then opens in its own window, with its own icon. On an iPhone or an iPad, the same
  entry opens the help, which shows how to add SFE to the home screen from Safari. The app keeps its own files (its
  page, scripts, styles and icons) on the device, so it opens even when the server can't be reached, but it never
  keeps your files, thumbnails or anything else that the server sends. After an upgrade of the server, the next page
  load uses the new version at once.
- **Share files to SFE from an Android phone**: once SFE is installed on an Android phone, it appears in the phone's
  share sheet. Share photos or other files from the gallery or any app and choose SFE. SFE then asks which folder
  should receive them, starting with your home folder, and uploads them there. You need the right to upload files
  into that folder. If you aren't signed in, SFE asks you to sign in first, and the files wait on the phone until
  then. Signing out forgets the files that weren't uploaded. iPhones and iPads don't let web apps receive shared
  files.
- **Network drive (WebDAV)**: an administrator can turn on **Open the space as a network drive**
  for a space (Settings › File management). Then the accounts that have the new right **Use the space as a network
  drive** (`files.webdav`, given to the Administrators group) can open the space's files at `/dav/<space>/` from
  Windows Explorer, macOS Finder, rclone or a WebDAV app. They sign in with their user name and an access token as
  the password, never with their own password. The new token sheet offers a token for a network drive and shows the
  address to connect to. Folder rules and rights apply as in the browser, and hidden files are listed. A drive can
  copy files in and out, make folders, and rename, move, copy and delete files and folders. What it deletes or
  replaces goes to the space's trash. When a file is saved over, its old content becomes a previous version (one
  every 15 minutes for each device), and the file keeps its tags, rating and favourites. A new setting, **macOS
  Finder's own files**, decides whether SFE should keep the `._name` and `.DS_Store` files that Finder writes, or
  throw them away (the default). The exposure check tells which spaces are open as a network drive, and warns when
  https isn't required.
- **Locks on the network drive**: apps such as Microsoft Office, Windows Explorer, macOS Finder and davfs2 can now
  lock a file while they edit it, so that another app on the network drive can't change it meanwhile. Finder now
  opens the space with write access. A lock ends when the app removes it, or after at most 60 minutes unless the app
  renews it. A new server setting, **Longest lock (minutes)**, changes that length. Locks don't stop changes made in
  the browser, and they end when the server restarts.
- **Help for the network drive**: a new help page shows how to connect Windows, macOS, Linux, rclone, Infuse, VLC,
  nPlayer and KOReader to the network drive. It also explains Windows' limits on large files and folders and how to
  raise them, and what a reverse proxy needs to pass on. Another new page shows how to back up a phone's camera to
  SFE with PhotoSync or FolderSync. When you make a token for a network drive, the **How to connect** button opens
  the help.
- **Folder tree**: the sidebar has a new **Folders** section that shows the folders of the library as a tree. Click
  a folder to open it, or click its arrow to see the folders inside it. The folder that you are in is marked, and
  the tree opens the folders above it. The tree remembers the folders that you opened, in this browser, and loads
  long lists of folders as you scroll. You can drop files and folders on a folder of the tree to move them there, or
  hold Ctrl to copy them. The arrow keys move through the tree and Enter opens a folder. On a phone, the tree button
  at the start of the path opens the tree in a sheet. For programs that use the API, `GET api/v1/browse/folders`
  lists the folders of a folder, page by page.
- **Photo details**: scans now read the date taken, the camera, the place and the ISO of photos and videos from
  their EXIF, XMP, IPTC or QuickTime metadata, and keep them in the index for the searches and the timeline to come.
  A new background task, **Read photo details**, reads them for the files that were indexed before. It starts by
  itself after the update. A rating that another program wrote in a file is taken when nobody has rated the file in
  SFE.
- **Search by photo details**: `taken:2024-07` finds the photos and videos taken in July 2024. `taken:>=2024` finds
  those taken from 2024 onwards, and `taken:2024-07-01..2024-07-31` those taken between two dates.
  `camera:"X100V"` finds a camera by its make or model, `iso:>3200` compares the ISO, and `gps:yes` finds the files
  that say where they were taken. A `-` before a term finds the other files. A new sort, **Date taken**, lists the
  results in the order they were taken, with the files without a date at the end. The search's explanation and the
  **?** summary know the new terms.
- **Timeline**: a new layout, **Timeline**, shows the photos and videos of the folder and all its sub-folders (or
  those that a search finds) in the order they were taken, newest first, grouped by month. The first photo of each
  day shows the day. A bar at the right shows the years: click or drag it to go to any month at once, even in a
  library of many thousands of photos, because SFE loads only the photos around the place you see. On a phone, drag
  the thumb at the right edge. The keys **,** and **.** move by month, **<** and **>** by year. The viewer and the
  slideshow go through the photos in the timeline's order. Photos without a date taken come last. For programs that
  use the API, `GET api/v1/timeline` counts the photos and videos of each month, and `GET api/v1/search` takes
  `picturesAndVideos=true`.
- **On this day**: a new card of the dashboard shows the photos and videos that were taken on today's date in
  earlier years, grouped by year. `GET api/v1/timeline/on-this-day` gives them to programs.
- **Date taken on the tiles**: when a search is sorted by **Date taken**, each file shows the date it was taken
  instead of the date it was last changed. Listings and search results of the API give `takenAt`.
- **Photo details in the properties**: the properties of a photo or a video now show the details that the camera
  saved in it. They show when it was taken (on the camera's clock, with its offset from UTC when the file gives it),
  the camera and the lens, the exposure, the aperture, the focal length and the ISO. They also show the place as
  coordinates, the title and the keywords. SFE reads them from the file when you open the properties, and shows what
  the index kept if the file can't be opened. No map is shown, and the place is sent to no website.

- **Command palette**: press Ctrl+K (⌘K on a Mac), or choose **Command palette…** in the ⋮ menu, and type a few
  letters. The palette finds your quick links and saved searches, the folders of the files that you opened last, the
  folders of the index whose names hold your words, the actions that you can use on the selection or the folder, and
  the pages of the administration. Its last line searches for the words that you typed.
- **List of keys**: press ? on any page, or choose **Keyboard shortcuts** in the ⋮ menu, to see the keys that you
  can use there: those of the folder, or of the viewer, the players, the slideshow or the editors when one is open.
  The new help page **Keyboard and command palette** lists every key.
- **A name for SFE on your home network**: on an External server that the other devices of your network may open,
  **Give SFE a name on the network** on System › Installation lets phones and computers open SFE at
  `http://sfe.local:<port>` instead of its address. It is off by default, and you can choose the name. SFE answers
  only on the private addresses that it listens on, never in Local mode or in a container, and it keeps quiet if
  another device already uses the name. While the name is announced, the exposure check mentions it and the QR code
  card offers its address too. Settings `Sfe:LocalName:Enabled` and `Sfe:LocalName:Name`, read at start.
- **Library health**: a new page, **Library health** in the ⋮ menu, shows ready-made searches with the number of
  files that each one finds. It finds temporary and junk files, empty files, media that can't be read, content that
  doesn't match its extension, names that other systems refuse, and the biggest files. Click a search to see its
  files, then select them and move them to the trash as usual. Anyone who can search the library can open the page.
- **Library health in the search**: `health:temp` finds temporary and junk files, such as `.tmp` files
  and the lock files of office programs. `health:broken` finds the photos, videos and audio files that a scan could not read.
  `health:badext` finds files whose content doesn't match their extension, for example a picture named `.mp4`.
  `health:name` finds names that Windows or other systems refuse. A `-` before a term finds the other files. Scans
  now check each file's name and the first bytes of its content: files that are already in the index get this check
  at their next scan.
- **Open SFE on your phone with a QR code**: the administration overview has an **Open on your phone** card with a
  QR code of SFE's address. If you opened SFE at `localhost`, the card offers the server's addresses on your local
  network instead. If a phone can't reach the server, for example because it is in Local mode, the card says why and
  what to change. Any account can also show a code of the page it is on, with **Open on your phone…** in the ⋮ menu.
  New route `GET api/v1/system/addresses` (right `server.settings`).
- **My favourites and ratings**: each account can add files to its own favourites, and files can get a rating of one
  to five stars, which everyone in the space sees. Click the heart on a file's picture or row, or choose **Add to my
  favourites** or **Rating** in its menu. In the viewer, press H for the heart and 0 to 5 for the stars, or click
  them in the viewer's bar. Those who may see a file but not rate it see its stars without being able to change them.
  **My favourites** in the sidebar and a new dashboard card list your favourites. They are not the built-in tag
  **Favorite**, which everyone in the space shares. The searches `fav:yes`, `rating:4`,
  `rating:>=4` and `rating:none` find them, a `-` before them finds the other files, and a search can be sorted by
  **Rating**. Ratings and favourites stay with the file as tags do: through a move outside SFE that a scan follows,
  the trash, and the removal of a duplicate. The copy that is kept takes the rating only when it has none, and it
  takes the favourites of both copies. When an account is deleted, its favourites are removed. The setting **Keep the
  tags of moved files** is now called **Keep the tags, ratings and favourites of moved files**. Files of connections
  can't have either yet. New rights `account.favourites` and `files.rate`, for the Administrators and Users groups.
  New routes `PUT api/v1/me/favourites`, `PUT api/v1/me/favourites/batch`, `PUT api/v1/file-ratings` and
  `PUT api/v1/file-ratings/batch`, and the search sort `rating`. Listings, searches and the answers about one item
  (a rename, an upload, the properties) give each file its `favourite` (the asker's) and its `rating`.
- **Slideshow**: the viewer can show the pictures of a folder or a search one after another. Press P in the viewer,
  or choose **Slideshow** in its ⋮ menu or in the folder's menu. Each picture stays 3, 5, 10 or 20 seconds, and this
  browser keeps your choice. Space pauses the slideshow, the arrow keys go to the previous or the next picture, and
  Esc stops it. Its small bar also offers shuffle, full screen, and videos, which then play to their end. The screen
  stays on while the slideshow plays, and the pictures fade into each other.
- **Saved searches**: the quick links can hold searches too. Each search link keeps its name, the search, the
  folder that it searches and the order of its matches. Search links count in the 100 links of the list. New routes
- **Saved searches**: the quick links can hold searches too. While a search is shown, click the pin button by the
  search box, or choose **Save this search…** in the search's menu, and give the search a name. The sidebar shows
  it with a magnifier, and a click runs it again in the same folder and in the same order. Its menu renames it and
  tags every file that it finds (**Tag every match…**). A new dashboard card, **Saved searches**, shows how many
  files each search finds (up to 10,000, with a plus above that). Saved searches count in the 100 links of the
  quick links and need no new right (`account.quickLinks`). New routes `POST api/v1/me/quick-links/search` and
  `PATCH api/v1/me/quick-links/{id}`. `GET api/v1/me/quick-links` gives each link an `id`, and a saved search its
  `query` and `order`. `POST api/v1/me/quick-links` moves links by `ids`, and `DELETE` removes one by `id`.
- **An order per folder**: a folder can keep an order of its own, for example by date, while you list the other
  folders by name. Choose the order, then click the new button next to the sort arrow (also in the folder's menu).
  Each account keeps its own orders on the server, and they follow a folder that is renamed or moved in SFE. New
  right `account.folderOrder` (Administrators and Users), new routes `api/v1/me/folder-order`, and
  `GET api/v1/browse` takes `folderOrder=true` and tells a folder's own order (`folderOrder`).
- **Change what you drew in the picture editor**: the select tool picks a shape or a text drawn since the last crop
  or turn. Move it, reshape it by its handles, change its colour or size, change a text's words with a double click,
  or delete it. Each change can be undone on its own.
- **Text in the picture editor**: click where the text should start and type. Four sizes, the colours of the drawing
  tools, and a background box that keeps the text readable on any picture.
- **Drawing in the picture editor**: a pen, lines, arrows, rectangles and ellipses, in any colour, in four widths, and
  filled or not for rectangles and ellipses. Hold Shift for straight lines, squares and circles. The browser
  remembers the colour, the width and the fill.
- **Rotate and flip in the picture editor**: turn a picture a quarter turn to the left or right, or mirror it from
  left to right or from top to bottom. Each change can be undone on its own.
- **The picture editor has a new layout, Redo and zoom.** The tools are in a column at the left (a row at the bottom
  on phones), the options of the tool in use are in a bar above the picture, and a status bar shows the zoom. Redo
  (Ctrl+Y) makes again what Undo took back. Zoom with − and +, Ctrl and the wheel, or two fingers, and **Fit** (0)
  fits the picture again. The crop ratios are listed by a ratio button. The menu entry **Crop…** is now called
  **Edit picture…**.
- **Audio files play in an audio player of SFE's own**, in the viewer and inside archives, instead of the browser's
  bar. It has the same keys as the video player (Space or K, J, L, M, R), a speed button with rates from 0.5× to 2×,
  a loop button, a volume slider, and the same right-click menu. On a phone, the controls that don't fit go into a
  **⋯** menu. The **Loop videos** setting now applies to audio files too.
- **Play next in the audio player**: when an audio file ends, the viewer plays the next audio file of the listing.
  The button turns it off, and the browser remembers that. A headset's buttons, the keyboard's media keys and a
  phone's lock screen can play, pause and skip to the previous or next audio file.
- **Public shares**: you can now give people who have no account a link to a file, a folder or a set of files.
  Public links are off in every space until an administrator turns them on in **Administration › Spaces & accounts ›
  Public link settings**. The same page can set the longest life of a link, require a password on every link, and
  limit how many files and folders one link gives. To make a link, right-click a file or a folder and choose
  **Share…**, or click **Share** in the selection bar. You can also share the folder that you are in, and the results
  of a search or of a saved search (the files that it finds at that moment). The dialog asks for a title, when the
  link stops working (30 days is proposed), a password, whether downloads are allowed and how many, and whether the
  folders inside are shown. It then shows the link with **Copy** and a QR code. **My account › Share links** lists
  your links, with how often they were opened and downloaded, and lets you copy, change or end each one.
  Administrators see every link of the space in **Administration › Spaces & accounts › Public links**, and can end
  any of them. A person who opens such a link (`share#…`) sees a page of its own: the password when the link has
  one, the shared files as tiles or a list, a viewer for pictures, videos, audio, text, documents (PDF, Markdown,
  CSV, JSON) and EPUB books, and the downloads that the link allows, with **Download all** as a zip file. The viewer
  shows the files even when the link allows no downloads, and only a download counts towards a link's download
  limit. The page works on phones, and it shows nothing else of SFE. A link checks its owner's rights at every
  request, so it stops working when the owner may no longer share what it gives. The exposure check names the
  spaces whose public links are on, and warns when SFE doesn't require https. See
  [docs/user-guide/sharing.md](docs/user-guide/sharing.md). The groups page shows two new rights, **Share with
  people without an account** (`files.share`) and **Manage public shares** (`shares.manage`). New settings
  `shares.enabled`, `shares.maxDays`, `shares.requirePassword` and `shares.maxItems` (`Sfe:Shares:*`), and new
  routes `api/v1/me/shares` and `api/v1/access/shares` for the owners and administrators (`api/v1/config` tells
  what the space allows, under `shares`), and `api/v1/shared` for the people who open a link (with
  `api/v1/shared/{id}/epub/…` for the files of a shared book). `api/v1/system/exposure` has two new items,
  `shares-on` and `shares-without-https`.

### Changed

- **A quieter library page.** The controls are grouped so that each part of the page shows a few buttons, and the
  rest is one click away:
  - The top bar has one **View** button in place of the layout buttons, the tile size slider and the details panel's
    button. It opens a panel with the layouts, the tile size and the **Details panel** switch.
  - The search box keeps the number of files found and the chip of where it searches. One options button (three
    sliders) holds **Filters…**, **Explain this search**, **Save this search…** and **Search syntax**. While the
    search has filters, the button shows how many.
  - After the folder's path, there are only two buttons: **⋯**, the folder's menu (tags, quick link, full path and
    more), and **+ New**, which makes a new folder or file or uploads files or a folder.
  - The sort is one button that shows the order, for example **↑ Name**. Its menu has the fields, the direction and
    **Keep for this folder**. A folder that keeps its own order shows a bookmark on the button, which says more
    clearly than the old icon that the order is kept.
  - The right-click menu starts with a row of buttons for **Cut**, **Copy**, **Rename**, **Share** and **Delete**.
    The ways to open an item are under **More ways to open ▸**, and its tags, favourite, rating, quick link, home
    folder and collections are under **Organise ▸**, so the list is shorter.
  - The selection bar is a coloured bar that stands out from the page. It has **Download**, **Move to…** and
    **Delete**, then **⋯** for the other actions and **×** to clear the selection. On a narrow window, it shows
    icons only.
  - At the bottom of the sidebar, **Manage tags** and **Trash** are rows like the quick links, and the space used and
    free is a thin bar under them.
- **Moves and copies show that data is still arriving.** Stripes slide along the progress bar while bytes arrive,
  even when the numbers change slowly on a large file, and the panel shows the speed. A move to another drive now
  shows its bytes and the time left, as a copy does. If no data arrives for ten seconds, the stripes stop and the
  panel says that the move or copy is still running.

- **The Docker image is built on Ubuntu 26.04 LTS, with ffmpeg 8.0.** Until now, it was built on Ubuntu 24.04, with
  ffmpeg 6.1. ffmpeg 8.0 is two years newer, so the exposure check no longer reports an old ffmpeg in the image. An
  existing container keeps its volumes, its settings, its index and its thumbnails: pull the new image and start it
  as before. The image is about 40 MB larger to download. See [Upgrading](docs/upgrading.md#to-21).

- **The Administrators group may change files**: in every space, the Administrators group now has the file
  management rights (create folders and files, rename, move, copy, compress, extract, upload, move to the trash and
  delete permanently). Until now, no group had them unless an administrator gave them. The update gives them once to
  the Administrators group of the spaces that you have. If its members should not change files, take the rights away
  from the group after the update: SFE doesn't give them back.
- The ? key now opens the list of keys instead of the search syntax. The ? button in the search box still opens
  the search syntax, and so does **Search syntax** in the list of keys.
- **Save a copy is the picture editor's main button, and it asks where the copy goes**: in the folder for edited
  pictures or next to the original. The place you chose last comes first, and Ctrl+S saves there without asking.
  **Save** (over the original) is now Ctrl+Shift+S. In the API, `POST /api/v1/editor/images` takes `place`
  (`output`, the default, or `beside`), and `GET /api/v1/editor/images/access` tells where the account may save a
  copy (`copyPlaces`).
- **The viewer's ⋮ menu, and a right click on a picture or a video in the viewer, have the whole item menu of the
  file**, as the listing has it: Rename…, Move to…, Delete…, Cut, Tags…, Compress… and the other entries are there
  too, after the viewer's own entries. They act on the file shown, not on the files selected in the listing. The
  listing's keys work on the file shown too: Del, Shift+Del, F2, Ctrl+X, Ctrl+C and Alt+Enter.
- **The viewer stays with the file that it shows.** When you rename the file, the viewer shows it under its new name,
  and a video goes on from where it was. When the file is deleted or moved, the viewer shows the next file, or the
  one before it if there is no next file, and closes when there is none left. If the change was made somewhere else,
  a message says that the file is no longer in the folder.
- **The selection bar's Move and Copy buttons are now called Move to… and Copy to…**, as in the item menu. Both
  buttons open a folder picker, and the new names say so.
- **The app downloads less before it shows the first folder**: about 952 kB instead of 1.08 MB, or 242 kB instead
  of 271 kB when compressed. The selection bar, the operations panel, the search syntax and the video player now
  load just after the folder shows. The styles of the text views, the help and the picture editor load when they
  are first needed.

### Fixed

- **A folder copy on an S3 connection that fails no longer leaves copied files behind.** SFE copies several files at
  once. When one of them failed, SFE stopped the others and deleted the copies that it knew were finished, but a copy
  that finished while SFE was stopping it could stay in the bucket. SFE now deletes those copies too.
- **Three packages with security advisories are updated.** CSV files are now read with PapaParse 5.7.2, because the
  versions before 5.7.1 could take a very long time to read a CSV file with many quoted fields (high,
  GHSA-2m3w-6mh6-8j3w). The server now uses Microsoft.Bcl.Cryptography 10.0.16 instead of 10.0.2 (high,
  CVE-2026-128145, GHSA-jhxf-6qff-p2jg). The web client now uses semver 7.8.6, because the versions before it could
  take a very long time to read some version ranges (moderate, GHSA-rfgr-cjwv-66j6).
- In the viewer, after a right click on the picture, a click elsewhere on the picture now closes the menu. Before, the
  menu stayed open.
- A video that is taller than it is wide (1080 × 1920, for example) no longer shows as a small black box while it
  loads. The player takes the video's shape at once when the index knows its size, and it keeps that shape while the
  video loads again after a jump.
- The **Help** link at the top of the help pages was only 20 pixels high, which is too small to tap well on a
  phone held sideways. It is now at least 24 pixels high.

- **A lowered storage limit could let an upload continue.** If SFE finished counting a home folder at the same
  moment as it read the accounts again, it could forget that count. Until the next count, the files that were
  written since then looked like free room, so the next part of an upload could be accepted when it should have
  been refused. SFE now keeps the count.
- When two requests needed the same new file in the index at the same moment, one of them could fail with a server
  error. This happened, for example, when the video player reported where a video was paused while a marker was
  added to the same video. SFE now tries again.
- **Signing out from the ⋮ menu no longer causes an error in the browser.** When you signed out while a folder was
  shown, SFE forgot the account's settings before the sign-in page appeared. The folder that was still on the screen
  then failed, and the browser's console showed the error "The configuration is not loaded yet". SFE now forgets the
  settings after the sign-in page has appeared.
- **The items of a folder no longer jump when a scan's panel appears above them.** When the panel of a scan appeared
  after the folder was shown, the items moved down for a moment before the page scrolled back to them, so a tap at
  that moment could open another item. The page now scrolls as soon as the panel appears.
- **A program that sends a damaged access token is now told that the token is wrong.** If the token held a character
  that a token never has, the server answered with an error (500) instead of saying that the token is not accepted
  (401).
- **The ⋮ menu fits a phone that is turned sideways.** The menu was taller than the screen, so its last entries, such
  as **Open on your phone…** and **Administration**, were out of reach. Now the menu scrolls inside itself.
- **The audio player's volume slider is easier to drag with a finger.** On a touch screen, the slider was only 16
  pixels high, so it was hard to grab. It now reacts to a touch anywhere in a height of 32 pixels.
- **The picture editor's tools keep their size on a phone that is turned sideways.** The column of tools was too
  short for all of them, so the buttons were squeezed to 22 pixels high. The tools are now in two columns there, and
  the status bar is hidden, as it is on a phone held upright.
- **Recent files records every file again when one account opens several files at the same time.** This happens,
  for example, when you use SFE on a phone and on a computer at once. The server sometimes answered with an error,
  and the file was missing from the dashboard's **Recent files** card.
- **The viewer keeps showing a file that you rename or delete while the folder changes elsewhere.** If the folder
  changed at the same moment, for example because another program wrote in it, SFE could read the folder again before
  the server had answered the rename. The viewer then thought that the file had gone: it showed the next file and said
  that the file had been moved or deleted elsewhere. SFE now waits for the answer before it reads the folder again.
- **Remove from index now counts every file that it keeps.** Before you remove a folder from the index, the dialog
  said how many of its files have tags, because SFE keeps those files with the moved files. SFE also keeps the files
  that have a rating, a description, or are in someone's favourites or in a collection, but the dialog didn't count
  them. The dialog now counts all of them and says what SFE keeps. For programs that use the API, the answers of
  `GET` and `DELETE api/v1/index/folder` have a new property, `keptFiles`.
- **A backup no longer fails when the database is busy for a moment.** On an install that uses SQLite, a backup
  failed with a server error (500) if SFE was writing to the database at the same moment. This could happen on the
  update page and in **Administration › System**. SFE now waits until the database is free, for up to 30 seconds.

## 2.0.0

The first stable version of 2.0. It has everything that is listed under 2.0.0-rc.1 below, and the change below.

### Added

- **The C# client library is on nuget.org.** Add it to a project with `dotnet add package Otools.Net.Sfe.Client`.
  The release's files still include the package. See
  [docs/reference/client-library.md](docs/reference/client-library.md#installing-it).

### Fixed

- **Markdown documents are cleaned with DOMPurify 3.5.1.** The version before it had a moderate security advisory
  (GHSA-qm7q-q8h9-jg8q). If DOMPurify can't read a document, the document is now shown empty.

## 2.0.0-rc.1

### Breaking

- **File fingerprints, version 2.** A file's fingerprint (duplicates, moved files) is now made from its first and
  last megabyte and its size (XxHash128), no longer from its first megabyte alone (SHA-1): files that differ only at
  their end are no longer taken for duplicates. Fingerprints read `2:` and 32 hexadecimal digits
  (in `api/v1/duplicates` and Sfe.Client's `DuplicateGroup.Fingerprint`). The update clears the old ones
  (SQL Server migration; SQLite at start) and the next scan makes them again, reading up to 2 MB of each file;
  meanwhile duplicates leave those files out and missing files recorded before are recognised by name, size and
  date. See [docs/upgrading.md](docs/upgrading.md#to-20).
- **The C# client library's package is `Otools.Net.Sfe.Client`** (was `Sfe.Client`), like its namespace
  (unchanged): a project referencing `Sfe.Client` changes that reference, not its code. The release's files are
  `Otools.Net.Sfe.Client.<version>.nupkg` and `.snupkg`, its symbols with SourceLink to the source on GitHub. See
  [docs/reference/client-library.md](docs/reference/client-library.md#installing-it).

### Added

- **Accounts can have an e-mail address** (for password resets by e-mail, coming next): `email` and
  `emailConfirmed` in the accounts of `api/v1/access/users`; an address set by an administrator counts as confirmed.
  Leaving `email` out of an update keeps the address; an empty one removes it. Existing accounts have none.
- **E-mail address in the account editor** (Administration › Access › Accounts): an administrator can set or
  remove an account's address, and the address counts as confirmed at once. A space's administrator can do this only
  for the accounts that belong to their space alone. When the address changes, SFE sends a message about it to the
  old address without naming the new one, and the server's log keeps a security line.
- **Reset its second step** in the account editor (it was **Turn off its second step**): with **Ask them to set up
  a new one at next sign-in**, ticked by default, the person must turn a new second step on before anything else
  (`?askNew=true` on `DELETE api/v1/access/users/{id}/second-step`, `secondStepAsked` in the accounts). The account's
  confirmed address is told when an administrator resets its second step or sets its password.
- **Send a reset e-mail** and **Make a reset code** in the account editor: an administrator lets the person choose a
  new password themselves. The e-mail goes to the account's confirmed address. The code is shown once, with a link, to
  give to the person; it works once, for 24 hours, on the sign-in page under **Have a code from an administrator?**.
  The route is `POST api/v1/access/users/{id}/password-reset`.
- **Ask for a new password at next sign-in** in the account editor: when an administrator sets someone else's
  password, the person must choose their own before they can do anything else (the page **Choose a new password**).
  The tick is on by default for someone else's account. In the API, `askPasswordChange` in `access/users`,
  `passwordChangeAsked` in the accounts, `passwordChangeRequired` in `session`, and the problem type
  `password-change-required` (403) until `PUT api/v1/session/password`. Access tokens are not stopped.
- **Forgot your password? Reset it by e-mail** from the sign-in page: when the server sends e-mail, the link under
  the form is **Reset the password**. You type the name of your account, SFE mails a code to its confirmed address,
  and the code with a new password signs you in. The second step at sign-in is still asked. **SFE's address for
  links** (`Sfe:PublicAddress`, on System › E-mail) adds a link to the message, which opens the form filled in.
  Server administrators can still recover their account with a code on the server's console.
- **Password resets by e-mail in the API**: `POST api/v1/session/password-reset` mails a code to the account's
  confirmed address, and `…/password-reset/complete` sets the new password with it. The first route gives the same
  answer for every name, and mails one account at most once a minute. A reset unlocks the account, signs it out
  everywhere and tells its address, but it doesn't sign in. The next sign-in still asks for the second step.
- **Reset by e-mail** on Administration › System › E-mail (`Sfe:Mail:ResetFor`): it chooses which accounts can
  reset a forgotten password with a code that SFE mails to them. The choices are every account (the default), every
  account except the server administrators, or none. The sign-in page offers these resets in a later step.
- **My account › E-mail**: you can add, change or remove your own e-mail address. You type your password, and SFE
  mails a code to the new address. The new address replaces the old one only after you type the code, and SFE tells
  the old address. The API routes are `api/v1/me/email`, `me/email/confirm` and `DELETE me/email` (with the
  password); access tokens can't use them.
- **E-mail settings** on Administration › System › E-mail (server administrators), and `Sfe:Mail:…` in the
  configuration: SFE can send mail through an SMTP server (STARTTLS or TLS required unless told otherwise) or write
  each message to a file. The page says what is missing, takes the SMTP password (kept protected, never shown
  again) and sends a test message showing the SMTP server's own answer. The exposure check mentions mail sent
  unencrypted to another computer. Nothing uses it yet: password resets by e-mail and notices to accounts come next.
  Off by default. Routes `GET api/v1/mail`, `PUT`/`DELETE api/v1/mail/password` (sessions only),
  `POST api/v1/mail/test`. See [docs/administration/system.md](docs/administration/system.md#e-mail).
- **Exposure check** on the administration overview, for server administrators: what SFE knows about how it is
  exposed to the internet, each point with the setting that changes it. A reverse proxy that doesn't say who its
  visitors are, plain http from the internet, https used but not required; on an External server also host names not
  limited, spaces open to guests, links followed out of the libraries, the Windows service as Local System, an old
  ffmpeg. "Nothing found" when all is well; a Local server only shows it when something is wrong. The
  getting-started checklist of an External server gains **Ready for the internet**, done while nothing is to fix.
  The proxy and the configuration's points also go to the security log. Route `GET api/v1/system/exposure`. See
  [docs/administration/README.md](docs/administration/README.md#exposure-check).
- **Use https only** on Administration › System › Installation (External servers): `Sfe:Security:RequireHttps`
  without editing a file, behind the setup code like the rest of the page. It applies once SFE starts again; SFE
  never turns it on by itself. See [docs/administration/system.md](docs/administration/system.md#installation).
- **Connections to typed addresses can be limited to named hosts** (`Sfe:Connections:AllowedHosts`), and failed
  sign-ins to storage providers are limited to 10 an hour per account: SFE can no longer be used to try passwords
  against any server. The connection rights say that the server itself contacts the addresses typed. See
  [docs/configuration.md](docs/configuration.md).
- **A second step at sign-in** (two-factor, TOTP): on its own page, My account › Second step at sign-in (found by
  "2FA" or "TOTP" in the administration's search), turn on a six-digit code from an authenticator app (Aegis,
  Google Authenticator, 1Password…) asked after the password, with ten one-time recovery codes. An administrator
  turns an account's off (a lost phone); a server administrator's console recovery turns it off too. Access tokens
  and the fast sign-in link don't ask for it. `Sfe:Security:RequireSecondStep` (`Administrators` or `Everyone`)
  makes it a rule: an account without one turns it on before anything else. The exposure check tells of
  administrators without one. Table `SecondSteps` (migrations `SecondSteps`). See
  [docs/administration/my-account.md](docs/administration/my-account.md#second-step-at-sign-in).
- **Sessions are kept by the server**: each sign-in is a row (when, from where, which browser), and signing out ends
  it on the server too, so a copied cookie stops working with it. My account › Password lists your sessions, each
  with End; an administrator sees and ends an account's in its editor. Routes `api/v1/me/sessions` and
  `api/v1/access/users/{id}/sessions`. A sign-in from an address your other sessions never used is told to them at
  their next load, with a link to the sessions (`api/v1/me/sessions/new-sign-ins`). Sessions from before the update are kept and get
  their row at their next request. A new table `Sessions` (SQL Server and PostgreSQL migrations `Sessions`).
- **Share links listed and revoked**: My account › Share links lists the links you gave to external players that still
  work, each with Revoke; an administrator can revoke every link an account gave. Links made before 2.0 work until
  they expire. A new table `ShareLinks` (SQL Server and PostgreSQL migrations `ShareLinks`). See
  [docs/administration/my-account.md](docs/administration/my-account.md#share-links).
- **Your own browser is no longer locked out with the strangers.** A browser that signed in to an account before is
  known to it (a signed cookie, a year): others' wrong passwords no longer lock it out, neither the account's lock
  nor the waits of their addresses; its own wrong passwords make it wait as any address. A new password or Sign out
  everywhere forgets it. See [docs/user-guide/signing-in.md](docs/user-guide/signing-in.md).
- **Sign out everywhere**: on My account › Password, end every other session of your account at once (a lost phone,
  a computer that isn't yours) without changing the password; an administrator can do it for another account from
  its editor, as for its password. Access tokens keep working. New right `account.sessions` (Administrators and
  Users), routes `POST api/v1/session/sign-out-everywhere` and `POST api/v1/access/users/{id}/sign-out`. See
  [docs/administration/my-account.md](docs/administration/my-account.md#password).
- **Weak passwords refused**: a new password may be neither one of the 10 000 most used passwords nor the account's
  name, and an administrator's needs at least 12 characters (`Sfe:Security:AdministratorMinimumPasswordLength`).
  Passwords set before keep working; signing in with one that breaks the rules shows a notice asking to change it
  (the sign-in's answer says `passwordWeak`). See [docs/administration/my-account.md](docs/administration/my-account.md#password).
- **Putting SFE on the internet**, a page of the help: the checklist of settings, a checked block for nginx, Caddy,
  Traefik and Apache (Apache never sends the scheme: `RequestHeader set X-Forwarded-Proto "https"`), IIS, Docker, a CDN
  in front, a fail2ban filter for refused sign-ins, the firewall. The exposure check links there.
  `docker-compose.yml` shows the port bound to `127.0.0.1` behind a proxy (Docker's ports pass by the host's
  firewall). See [docs/administration/internet.md](docs/administration/internet.md).
- **`Sfe:Security:ForwardLimit`** (default 1): a CDN in front of a reverse proxy, its ranges in `TrustedProxies` and
  the limit at 2, gives each visitor their own address again instead of the CDN's. See
  [docs/configuration.md](docs/configuration.md#sign-in-accounts-and-spaces).
- **Portable packages with each release on GitHub**: the release of each version on the
  [Releases page](https://github.com/otools-net/SimpleFileExplorer/releases) has the Windows package
  (`SFE-<version>-win-x64.zip`, which holds `Sfe.Api.exe`) and the Linux AppImage. It also has `SHA256SUMS.txt`, so
  that you can check the downloaded files. See [docs/installation.md](docs/installation.md#portable-packages).
- **Docker compose examples for more setups**, each in its own folder under `docker/`: PostgreSQL, https behind
  Caddy, https behind Traefik, a reverse proxy on the host, several libraries, and e-mail. The README lists them. See
  [docker/README.md](docker/README.md).
- **PostgreSQL** (15 or later) as a third database, next to SQLite and SQL Server: `Sfe:Database:Provider` =
  `Postgres` and a connection string `Host=…;Database=…;Username=…;Password=…`. SFE creates and upgrades its
  databases (schema `sfe`, one database per space), names and tags match whatever their case (Unicode, not ASCII
  only), full paths follow the file system. Backups name its databases, to save with `pg_dump`. For new installs:
  an existing one can't be moved to it. See [docs/configuration.md](docs/configuration.md#database) and the compose
  example in [docs/docker.md](docs/docker.md#with-postgresql).

### Changed

- **New installs keep links leading out of a library read-only** (`Sfe:Security:LinksOutsideLibrary: ReadOnly`,
  written by the setup): a link someone puts in a library can't be used to change files elsewhere on the server.
  Existing installs keep `Follow`. See [docs/configuration.md](docs/configuration.md).

- **The Docker image of the last release is rebuilt every week** on the newest base system and ffmpeg (same SFE):
  pulling `latest` brings their security fixes. See [docs/docker.md](docs/docker.md#image-tags).

### Fixed

- **The repository's `docker-compose.yml` starts again as it is.** Docker Compose refused the file ("environment
  must be a mapping") because every line under `environment:` was a comment. The file now sets the time zone (`TZ`)
  to UTC, which was already the default.
- **SFE now stops writing a zip download as soon as the browser cancels it.** This applies to folders and selections
  that you download as a zip, from the library or from a connection. Before, some of the zip's writes did not check
  whether the download was cancelled.
- **On Windows, an upload no longer fails because another program reads one of SFE's files.** A virus scanner can
  open a file for a moment just after SFE writes it. Before, a part of an upload could then fail with error 500. Now
  SFE waits and tries again for about a second and a half. Saving the settings works the same way.
- **When SFE can no longer read the settings of the libraries, the server's log now says so.** This happens when the
  accounts' database stops answering after SFE has read it. SFE then uses the server's settings until the database
  answers again, as before. Before, the log showed nothing. Now it shows one warning, and one more line when the
  database answers again.
- **An error in a part of SFE that follows folder changes is now in the server's log.** Before, SFE dropped the
  error without a trace. The other parts are still told about the change, as before.
- **Help links to a heading open the page at that heading** (`help?page=…#section`): it scrolled while the page
  was still hidden, and the pictures above, loading after, pushed the heading down.
- **The picture editor no longer holds a whole picture in memory while saving**: what the browser sends (up to
  200 MB) goes through a temporary file of the work folder.
- **Flash viewer on Safari (iPhone, iPad, Mac):** movies play; Ruffle's player was refused there and only an error
  showed.
- **Flash viewer on phones:** the volume slider is as tall as a finger (it was 16 px high, hard to grab).
- **Security: a search holds at most 40 terms and 1 000 characters.** Each term costs one more pass over the index,
  and anyone allowed to search (guests too) could send hundreds at once; a longer search is refused with the reason.
  See [docs/reference/search-syntax.md](docs/reference/search-syntax.md).
- **Security: a wrong access token no longer blocks the right ones from the same address.** Wrong tokens are counted
  per token; an address is refused every token only after trying 20 different wrong ones. Asking again and again for
  an administrator's recovery code no longer floods the console (the code is shown when new) nor the log (once a
  minute).
- **Security: isolation headers.** Every answer says that other sites may not keep a handle on SFE's windows
  (`Cross-Origin-Opener-Policy`) nor load its answers into their pages (`Cross-Origin-Resource-Policy`; the same site
  may when a data server is set), and that the camera, microphone, location, payment and USB are never used
  (`Permissions-Policy`).
- **Security: strangers are no longer told SFE's version and how it runs.** `GET api/v1/migration` and
  `GET api/v1/setup` give the version and the hosting (Docker, systemd, Windows service…) only while an update is due
  or the setup is open, with the setup code, or after sign-in; otherwise `appVersion` is empty, `databaseVersion`
  null and `hosting` `other`. A scanner can't pick out the servers of one version.
- **Security: connections refuse private addresses written in other forms.** An address typed for a WebDAV, SFTP or
  FTP connection that carries a private IPv4 address in IPv6 (NAT64 `64:ff9b::`, 6to4, Teredo, `::a.b.c.d`), or falls
  in a range kept for special uses (benchmarking, documentation), is refused like `10.0.0.0/8` unless
  `Sfe:Connections:AllowPrivateAddresses` is on.
- **Security: a reverse proxy that doesn't say it is one no longer makes every visitor "this computer".** Behind
  nginx with a bare `proxy_pass` (no `proxy_set_header` lines), a Local server answered the whole internet and the
  setup link and fast sign-in counted strangers as the server's own computer. SFE now also reads what the browser
  says about the page it comes from (`Origin`, `Referer`, `Sec-Fetch-Site`): a page of another host is not this
  computer. Programs on the computer itself (curl, an external player) work as before.
- On phones, **Administration** at the top of an administration page (back to the list of sections) was too small a
  target for a finger: it is now 24 px high.
- **Recent files** put the file just opened below others when the server's clock had gone back since (a time
  sync): it now comes first.

## Earlier versions

- 1.x (1.33.0 to 1.87.0): [changelog/1.x.md](changelog/1.x.md)
