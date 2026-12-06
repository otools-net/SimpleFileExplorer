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
