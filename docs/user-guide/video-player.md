# Video player

Videos play in SFE's own player, in the [viewer](viewer.md) or in a window of its own. Audio files have a player of
their own in the viewer ([below](#audio-files)).

![A video in the viewer](../images/video-viewer.png)

## Controls

| Control | Key | |
|---|---|---|
| Play / pause (also a click on the picture) | Space or K | |
| Seek bar | | Shows [trickplay](../administration/trickplay.md) frames above it while you hover or drag, when the video has them |
| Back / forward | J / L | Jumps by **Jump back / forward** (10 s by default, [Playback](../administration/playback.md)) |
| Speed (`1×`) | | Lists the rates, 0.5× to 2× |
| Chapters (a list) | | Shown when the video has chapters: lists them, and a click goes to one ([below](#chapters)) |
| Markers (a pin) | | For a video of the library: opens the Markers panel, with the markers and the A-B loop ([below](#markers-and-a-b-loop)) |
| Audio and subtitles | | Shown when the video has subtitles or several sound tracks: lets you choose them ([below](#sound-tracks-and-subtitles)) |
| Loop | R | Starts the video over when it ends; whether it is on when a video opens is the **Loop videos** setting (off by default) |
| Camera | S | Saves the frame on screen as a PNG at the video's resolution, named after the video and the position (e.g. `Holiday 1-23.png`); in Firefox with `privacy.resistFingerprinting`, allow the permission it asks for first (see [picture editor](picture-editor.md#good-to-know)) |
| Mute | M | |
| Cinema mode | C | In the viewer: the player spans the whole width of the window and the video is enlarged to it (as YouTube's theater mode); press again for the default view. Remembered by this browser |
| Full screen | F | On a phone or tablet a wide video turns the screen sideways, and back when you leave full screen (where the browser allows it, e.g. Chrome on Android; an iPhone turns by itself) |
| Convert (⟳) | | Shown when the server can convert videos: plays the video converted by the server, from where it is (see below) |

![Trickplay frames above the seek bar](../images/player-trickplay.png)

On a touch screen, double-tap the left or right of the picture to jump (keep tapping to jump further), and hold a
finger on the right of a playing video for 1.5 s to play it at 2× until you lift it.

The controls stay on one line. When the player is too narrow for all of them (a phone, a small window), the length
of the video leaves the time first (`0:12` instead of `0:12 / 1:05`), then the buttons leave from the right (Cinema
mode first, Back last) into a **⋯ More actions** button at the end of the line: it lists them, with a check mark next
to Loop or Cinema mode when they are on, and **Speed** opens its rates in place. **Play**, **Mute** and
**Full screen** always stay. A very small video is shown wider, so that these stay visible.

![On a phone: the buttons that don't fit, in the More actions menu](../images/player-phone-more.png)

## Its menu

A right click on the video (in the viewer, or in its own window) opens a menu with the player's controls: **Play** /
**Pause**, **Speed** (its rates in the menu's place; **Back** returns), **Loop**, **Mute**, **Save this frame**,
**Full screen** and, where the browser has it, **Picture in picture**. In the viewer the file's menu follows (Open in
a new window, **Copy link at this time**, Open in new tab, Download…); in its own window, Copy link at this time,
Download and Copy full path. Hold **Shift** for the browser's own video menu.

## Chapters

When a video of the library has chapters, the seek bar shows a small gap where each chapter starts, and the time
above the bar names the chapter that you point at (`12:40 · 3. The storm`). The **Chapters** button (a list) shows
the chapters in order: the one that is playing has a check mark, and a click on a chapter goes to its start. SFE reads
the chapters with ffmpeg when you open the video, so videos have none when the server has no ffmpeg.

## Sound tracks and subtitles

The **Audio and subtitles** button (a small screen with lines of text) lists the sound tracks and the subtitles of a
video of the library.

Some videos have several sound tracks, for example the film in two languages, or a commentary. When the server can
convert videos, the **Audio and subtitles** button lists the sound tracks with their language and their name, and a
check mark shows the one that plays. A browser plays only the sound track that the file marks as its default, so when you
choose another track, the player switches to the [server's conversion](#formats-the-browser-cant-play), with the track that you chose,
from where the video is. The track stays chosen while you watch the video.

The subtitles can be inside the video file (many MKV and MP4 files have them), or in a subtitle file beside the
video with the same name, such as `Holiday.srt` or `Holiday.vtt` next to `Holiday.mkv`. The list shows each one with
its language and its name, and **Subtitles off** hides them, which is how a video starts. When you choose subtitles
that are inside the file, the server takes them out of the video with ffmpeg the first time, which can take a moment
for a long film on a slow drive, and then keeps them in its cache until the video changes. Subtitles that are
pictures (from a DVD or a Blu-ray) can't be shown, and aren't listed. Subtitles also follow the
[server's conversion](#formats-the-browser-cant-play) when the video plays converted.

## Markers and A-B loop

A marker names a moment of a video, so that you can find it again: a scene, a goal, the start of a song. The
**Markers** button (a pin) opens a panel above the controls. To add a marker where the video is, type a name if you
want one, and click **Add for me** or **Add for everyone**:

- A marker **for you** is yours alone: nobody else sees it. It needs the right `account.playback`, the same one that
  remembers what you watched.
- A marker **for everyone** is seen by everyone who can see the video. It needs the right `files.markers`
  (**Mark moments in videos for everyone**), which the Administrators and Users groups have.

![The Markers panel over a video, with two markers and a loop from 0:14 to 0:22 on the seek bar](../images/player-markers.png)

The panel lists the markers in order, and a click on one goes to that moment. On the seek bar, each marker is a dot
above the track: white for yours, in the accent colour for those of everyone. The bin next to a marker removes it,
when you may change it. Markers stay with the video when you rename or move it in SFE, and they go when the video is
deleted.

The **Loop from A to B** part of the panel plays one part of the video again and again, for example to learn a dance
step or a guitar riff. Click **A** where the part starts and **B** where it ends: the seek bar shows the part as a
band, and the video goes back to A each time that it reaches B. **Stop looping** lets the video play on. The loop is
kept only while the video stays open.

## Resume and watched files

SFE remembers how far you played each video and audio file. Each account keeps its own, and you need the right
`account.playback`, which the Administrators and Users groups have. Visitors without an account have none.

- **Resume where I left off**: when you open a file that you stopped part-way through, it goes on from where you
  stopped. For a few seconds, a note over the player says where it started, with a **Start over** button that goes
  back to the beginning. To change this, right-click the player (or open the viewer's ⋮ menu) and choose **Resume
  where I left off**. **Yes, and offer to start over** is the default. **Yes, without asking** goes on without the
  note, and **No, start from the beginning** always plays files from the start. This browser remembers your choice.
  A file that you stopped in its first 10 seconds starts from the beginning.
- **Watched files**: a file counts as watched when you played it to the end, or stopped it in its last 30 seconds or
  its last 5 % (whichever is longer) after its middle. That covers the credits of a film. A watched file plays from
  the beginning next time.
- **On the tiles**: a file that you started shows a thin bar along the bottom of its picture, as long as the part
  that you played. A watched file shows a tick instead. The list view shows them on the small picture of each row.
- **Mark as watched** and **Mark as unwatched** are in the menu of a video or audio file, and in the menu of a
  selection. **Mark as unwatched** also forgets where you stopped.
- **Search**: `watched:yes` finds the files that you watched, and `watched:no` the others. For example,
  `watched:no type:video` lists the videos that you haven't watched yet
  ([search syntax](../reference/search-syntax.md#favourites-and-ratings)).

The player tells SFE where it is about every 15 seconds while a file plays, and again when you pause it, close the
viewer, open another file or leave the page. Renaming or moving a file in SFE keeps what you watched; deleting it
forgets it. The files of connections don't keep it.

PDF documents and books keep how far you read them in the same way ([Where you stopped
reading](text-files.md#where-you-stopped-reading)). The **Continue** card of the [dashboard](browsing.md#dashboard)
lists what you started and haven't finished.

![A video that goes on from where it stopped, with its Start over button](../images/player-resume.png)

## Audio files

Audio files (MP3, FLAC, OGG, WAV and the others that the server lists as audio) play in the viewer, in SFE's audio
player. It shows the file's title, a seek bar with the position and the length under it, and one row of controls.
Audio files inside an [archive](archives.md) play in it too.

![An audio file in the viewer](../images/audio-player.png)

| Control | Key | |
|---|---|---|
| Play / pause | Space or K | The file starts to play when it opens, if the browser allows it |
| Back / forward | J / L | Jumps by **Jump back / forward**, as for videos |
| Speed (`1×`) | | Lists the rates, 0.5× to 2× |
| Loop | R | Starts the file over when it ends; the **Loop videos** setting decides whether it is on when a file opens |
| Play next | | When the file ends, the viewer goes on with the next audio file of the listing, skipping the files that aren't audio. It is on at first, and this browser remembers when you turn it off. Loop wins over it |
| Mute | M | |
| Volume | | A slider. On a phone, use the phone's own volume buttons instead |

The arrow keys still show the previous or the next file of the folder, as in the rest of the viewer. A right click on
the player opens the viewer's menu, with **Play**, **Speed**, **Loop** and **Mute** first.

The controls of your device work too, where the browser supports them: the play, pause, previous and next buttons of
a headset or a keyboard, and the media controls on a phone's lock screen. The previous and next buttons go to the
previous or the next audio file of the listing.

When the player is too narrow for all its controls, the volume slider leaves the row first. Then the other buttons
leave from the right into a **⋯ More actions** button. **Play** and **Mute** always stay.

![The audio player on a phone](../images/audio-player-phone.png)

### Music tags

Most music files hold tags that say what the music is: the title, the artist, the album, the track number, the year
and the genre. Scans read these tags in MP3, FLAC, Ogg Vorbis, Opus, M4A, WAV and WMA files (ID3, APE, Vorbis
comments, MP4 and RIFF tags).

- The player shows the title from the tags instead of the file's name, with the artist and the album under it. Hover
  the title to see the file's name. The media controls of a phone's lock screen show the title, the artist and the
  album too.
- The **Music** section of the [Properties](managing-files.md#properties) sheet and of the details panel lists every
  tag that the file has.
- Search the tags with `artist:`, `album:`, `genre:` and `year:`, and sort a search by **Artist**
  ([Music tags](../reference/search-syntax.md#music-tags)).

A scan reads the tags of new and changed files. After an update to 2.1, the **Read music tags** task reads the tags of
the files that were already in the library ([Background tasks](../administration/background-tasks.md)). SFE never
changes the tags of a file.

## Music player

The music player plays audio files one after another at the bottom of the window, while you go on browsing. It stays
when you open another folder, search, or go to another page of SFE. If you reload the page or open SFE again, the
player comes back with the same queue, paused where it was. Your browser keeps the list of files for this, not the
server, so another browser or device has its own queue.

![The music player at the bottom of the window](../images/music-player.png)

To start it, right-click a folder (or touch and hold it on a phone) and choose **Play the music in this folder**. The
same command is in the menu of the folder that you are viewing, and in the menu of folder links. The player plays the
audio files of that folder in the order of the listing. Sub-folders are left out. In a large folder, SFE reads the
next files while the music plays, so the folder never has to load all at once.

You can also add files to it:

- **Add to queue** in the menu of audio files adds them at the end of the queue. If nothing is playing, they start
  playing.
- **Play after the current track** adds them right after the track that is playing now.
- In the viewer, the button **Keep playing while you browse** (also in the player's menu) closes the viewer and goes
  on with the same file in the music player, from where it is, followed by the next audio files of the folder.

The bar shows the title (from the [music tags](#music-tags) when the file has them), the seek bar, the times, the
controls of the [audio player](#audio-files) and these buttons:

| Button | Key | |
|---|---|---|
| Previous track / Next track | < / > | Plays the track before or after this one in the queue |
| Shuffle | | Plays the tracks after this one in a random order. Turn it off to play them in their order again |
| Repeat | | Click once to start the queue again after its last track, twice to play the same track again and again, and a third time to stop repeating |
| Queue | Shift+Q | Shows the list of tracks above the player (a sheet on a phone) |
| Close the player | | Stops the music and empties the queue |

Shift+P plays or pauses the music on every page. These keys don't work while you type in a field, or while a dialog or
the viewer is open. When another video or audio file starts to play with its sound on (in the viewer, for example),
the music player pauses.

![The queue above the music player](../images/music-queue.png)

In the queue, click a track to play it, use the arrows to play it earlier or later, and **Remove** to take it out.
The queue holds up to 1,000 tracks: when a large folder goes past that, the tracks that were played long ago leave the
queue.

On a phone, the bar shows the title, **Play** and **Next track**. Shuffle, repeat and **Close the player** are at the
top of the queue.

![The music player on a phone](../images/music-player-phone.png)
![The queue on a phone, over the music player](../images/music-queue-phone.png)

The next track starts when the one before it ends, with a short pause between them: SFE doesn't play tracks without a
gap. The phone's lock screen and a headset's buttons control the music player as they control the audio player, and
their previous and next buttons go through the queue.

### Playlists

SFE opens playlist files (`.m3u` and `.m3u8`) in the viewer as their list of tracks. Click **Play** to play the
playlist in the music player, **Add to queue** to add its tracks at the end of the queue, or a track to play the
playlist from that track. To change a playlist as text, choose **Open as text** in its menu.

![A playlist in the viewer](../images/playlist-viewer.png)

SFE finds the files of a playlist in this way:

- A path such as `Rock/Song.mp3` or `..\Rock\Song.mp3` is read from the playlist's folder. Both `/` and `\` can
  separate the folders.
- A full path, such as `D:\Music\Song.mp3`, works when it points inside the library's folder on the server. A
  playlist that another computer made with its own full paths can't be played, because those paths don't exist on the
  server.
- SFE never plays web addresses (`http://…`) from a playlist: it plays only the files of the library.

The entries that SFE can't play are greyed out with their text: a file that isn't there, a file that you aren't
allowed to open, a file that isn't audio, or a web address.

To save the queue as a playlist, open the queue and click **Save as a playlist…**. Choose a folder and a name, then
click **Save**. SFE writes an `.m3u8` file with the title and the length of each track and paths that start from the
playlist's folder, so the playlist keeps working when you move or copy the folders together. Saving a playlist is an
upload: you need the right to upload files to that folder, and if the name is already taken, SFE asks what to do as it
does for other uploads.

## Formats the browser can't play

When the browser can't play a video (AVI, WMV, many MKV files, HEVC pictures), the player asks the server to convert it
while it plays, if the server has ffmpeg and you have the right to (see
[Playback](../administration/playback.md#videos-converted-by-the-server)). It goes on from the same position and the
seek bar keeps the video's whole length; a jump further than what has arrived takes a second or two, while the server
starts again from there. A video that plays without sound or picture can be converted by hand with the ⟳ button.
If the server can't convert it either (it may be busy with as many videos as it allows), the viewer says so and offers
the external player and the download.

## Its own window

![The player in a window of its own](../images/player-page.png)

**Open in a new window** (W, in the viewer) moves the video to a window of its own, going on from the same position.
That window always stays dark, whatever the theme.

## External player

The viewer's ▶ **Open in …** button (also offered when the browser can't play a format) opens the video or audio file
in a player app installed on the device, such as VLC, through a link the app registered. The administrator picks the
player in [Playback › External player](../administration/playback.md#external-player).

The player app doesn't have your browser's sign-in, so the address it gets is a **link of its own** to that one file.
It works without signing in for a while (6 hours by default, enough for a film: the player asks again at every seek),
and stops earlier when your account's password changes, the account is disabled, or it loses the right to use
external players. Anyone holding the link can play the file until then: share it as you would the file.

The app streams the file from SFE (or from the [data server](../administration/playback.md#data-server)),
so the device must reach that address.
