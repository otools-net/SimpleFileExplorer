import { icu } from '../../core/i18n/icu';

/** The texts of the playlist view (playlists.md). */
export const playlistTexts = {
    play: () => $localize`Play`,
    playHint: () => $localize`Play the tracks of this playlist in the music player, from the first one.`,
    add: () => $localize`Add to queue`,
    addHint: () => $localize`Add the tracks of this playlist to the end of the music player's queue.`,
    playFrom: () => $localize`Play the playlist from this track.`,
    summary: (count: number, left: number) =>
        left
            ? icu(
                  $localize`{count, plural, one {# entry} other {# entries}}, {left, number} of them can't be \
played`,
                  { count, left },
              )
            : icu($localize`{count, plural, one {# entry} other {# entries}}`, { count }),
    truncated: () => $localize`The playlist is longer: only its first 5,000 entries are shown.`,
    missing: (text: string) => $localize`Not found: ${text}:path:`,
    web: () => $localize`A web address: SFE plays only the files of the library.`,
    notAudio: () => $localize`Not an audio file.`,
    failed: () => $localize`Could not read the playlist.`,
    loading: () => $localize`Reading the playlist…`,
};
