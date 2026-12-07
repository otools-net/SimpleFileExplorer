# Interface

**Administration › Interface**: colours, listings and the search box, as defaults of the space or of the server,
and the server's [branding](#branding). Most of these settings can also be changed by each user for themselves in
[My account](my-account.md). Right: `settings.interface`.

## Appearance

![Interface › Appearance](../images/admin-interface-appearance.png)

| Setting | |
|---|---|
| **Default theme** | `Follow the device` (default) uses the light or dark mode of each computer or phone; `Dark` and `Light` force one (`Sfe:Appearance:Theme`) |
| **This browser's theme** | Applied at once, without saving: **Light** or **Dark**, kept in this browser even if the default changes later, or back to the **Server default**. Other browsers and devices are not changed |

The separate video player window always stays dark.

### Reading text files

How [text files](../user-guide/text-files.md#reading-settings) read in the viewer, for the accounts and browsers that
haven't changed them: **Colours** (as the app, light, sepia or dark) and **Font of the device** (the name of a font
installed on the reader's device, used where a font is "The font named below"); then, for **notes and documents**
(`.txt`, `.md`, `README`…) and for **code, logs and settings**: the font, text size, line height, width, margins,
wrapping and line numbers (`Sfe:Reading:…`, see [Configuration](../configuration.md)).

Each account can make its own (**My account › Settings**, or **Save as my default** in the reading settings), and
each browser keeps its own changes over them.

## Browsing

![Interface › Browsing](../images/admin-interface-browsing.png)

| Setting | Default | |
|---|---|---|
| **Items per page** | 120 | Files and folders loaded at a time; more load as you scroll |
| **Largest page** | 1000 | The most a client may ask for at once (all settings view) |
| **Pictures per folder** | 4 | [Folder pictures](../user-guide/browsing.md#folder-pictures) in the grid and one-per-row views: 4 makes a 2×2 grid, 9 a 3×3 grid, up to 16; 0 lists folders without pictures |
| **Start page** | Dashboard | What opens at SFE's address alone (a bookmark, a new tab): the [dashboard](../user-guide/browsing.md#dashboard), the [home folder](../user-guide/browsing.md#home-folder) (the top of the library without one) or the top of the library; each user can choose their own |
| **Show changes made outside SFE** | on | The folder viewed is [listed again](../user-guide/managing-files.md#seeing-changes-made-elsewhere) when another program changes it on the disk; each user can switch it off in their own settings |
| **Copy full paths** | off | [Copy buttons](../user-guide/browsing.md#copying-full-paths) for the server's full path of folders and files; also needs the right `files.copyPaths` |
| **Show resolutions** | on | Photo and video sizes in pixels next to their file size, in listings and the viewer |
| **Show durations** | on | How long videos and audio files last |
| **Mark high and low resolution** | off | **HR** / **LR** labels on previews, by the two thresholds below |
| **Photos are high resolution from (pixels)** | 1500 | Shorter side from which a photo is HR |
| **Videos are high resolution from (pixels)** | 720 | Shorter side from which a video is HR |

Resolutions and durations come from scans ([Scanning › Indexing](scanning.md#indexing)); hiding them doesn't stop them
being searched. The thresholds also decide what `r:hr` and `r:lr` find, marks on or off.

## Search

![Interface › Search](../images/admin-interface-search.png)

| Setting | Default | |
|---|---|---|
| **Results per page** | 120 | Search results loaded at a time |
| **Largest page** | 1000 | The most a client may ask for at once (all settings view) |
| **Explain searches** | on | The speech-bubble button that [puts a search into words](../user-guide/search.md#explanations) (all settings view) |
| **Searches remembered** | 10 | The [search history](../user-guide/search.md#search-history) each browser keeps; 0 keeps none |

**Clear search history** forgets the searches kept by this browser; other browsers keep theirs.

## Branding

![Interface › Branding](../images/admin-interface-branding.png)

**Administration › Interface › Branding** changes how SFE presents itself to everyone who opens it, on the sign-in
page too. These are settings of the whole server, so only server administrators can change them (right
`server.settings`).

| Setting | |
|---|---|
| **Server name** | The name that the top bar, the sign-in page and the browser's tab show instead of SFE. It can have up to 40 characters, on one line. Leave it empty to show SFE (`Sfe:Branding:Name`). |
| **Accent colour** | The colour of buttons, links and selected items, written as # and six hexadecimal digits, such as `#2f6fe0`. Leave it empty to use SFE's amber (`Sfe:Branding:Accent`). |

Under the settings, you can also pick the colour with a colour picker, and **Use SFE's colour** empties the field.
The preview shows the shade of the colour that each theme uses. An accent colour must stand out from the background
of the page, with a contrast of at least 3 to 1. If the colour that you chose is too dark for the dark theme, SFE uses
a lighter shade of it on that theme. If it is too light for the light theme, SFE uses a darker shade there. The
preview tells you when this happens. Every page shows the colour from the moment it appears, so SFE's own amber never
flashes first.

### Logo and sign-in picture

- The **logo** replaces SFE's folder in the top bar and on the sign-in page. Use a PNG, JPEG or WebP picture of up to
  1 MB and 2048 × 2048 pixels. A square or wide picture with a transparent background looks best.
- The **sign-in picture** fills the page behind the sign-in form. Use a PNG, JPEG or WebP picture of up to 10 MB and
  40 million pixels.

Click **Choose a picture…** to send a picture, **Replace…** to send another one, or **Remove** to show SFE's own
again. SVG pictures aren't accepted, because they can hold scripts. SFE keeps the pictures in a `branding` folder next
to its settings file, and a [backup](system.md#maintenance) includes them.

![The sign-in page with a logo, a name and a picture](../images/login-branding.png)

The app installed on a phone or computer keeps the name SFE under its icon.
