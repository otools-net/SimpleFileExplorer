import { icu } from '../../core/i18n/icu';
import { RepeatMode } from './queue-tracks';

/** The texts of the mini player, its queue and their toasts (agents/docs/features/mini-player.md). */
export const miniTexts = {
    player: () => $localize`Music player`,
    previous: () => $localize`Previous track`,
    previousHint: () => $localize`Play the track before this one in the queue (<).`,
    next: () => $localize`Next track`,
    nextHint: () => $localize`Play the next track in the queue (>).`,
    shuffle: () => $localize`Shuffle`,
    shuffleHint: (on: boolean) =>
        on
            ? $localize`The tracks after this one play in a random order. Click to play them in their order again.`
            : $localize`Play the tracks after this one in a random order.`,
    repeat: (mode: RepeatMode) =>
        mode === 'one'
            ? $localize`Repeat this track`
            : mode === 'all'
              ? $localize`Repeat the queue`
              : $localize`Repeat`,
    repeatHint: (mode: RepeatMode) =>
        mode === 'one'
            ? $localize`This track plays again and again. Click to stop repeating.`
            : mode === 'all'
              ? $localize`The queue starts again after its last track. Click to repeat only this track.`
              : $localize`The queue stops after its last track. Click to start the queue again after its last \
track.`,
    queue: () => $localize`Queue`,
    queueHint: (open: boolean) =>
        open
            ? $localize`Hide the list of tracks in the queue (Shift+Q).`
            : $localize`Show the tracks in the queue (Shift+Q).`,
    close: () => $localize`Close the player`,
    save: () => $localize`Save as a playlist…`,
    saveHint: () => $localize`Save the tracks of the queue as a playlist file in a folder that you choose.`,
    closeHint: () => $localize`Stop the music and empty the queue.`,
    count: (count: number) => icu($localize`{count, plural, one {# track} other {# tracks}}`, { count }),
    more: () => $localize`More tracks of the folder are added as the queue plays.`,
    moveUp: () => $localize`Move up`,
    moveUpHint: () => $localize`Play this track earlier.`,
    moveDown: () => $localize`Move down`,
    moveDownHint: () => $localize`Play this track later.`,
    remove: () => $localize`Remove`,
    removeHint: () => $localize`Take this track out of the queue.`,
    playThis: () => $localize`Play this track now.`,
    playing: () => $localize`Playing now`,
    empty: () => $localize`The queue is empty. Right-click an audio file or a folder to add music to it.`,
    cantPlay: (name: string) => $localize`Could not play “${name}:name:”. The queue goes on with the next track.`,
    noMusic: () => $localize`There are no audio files in this folder.`,
    notLoaded: () => $localize`Could not read the folder. Try again in a moment.`,
    playlistNotRead: () => $localize`Could not read the playlist. Try again in a moment.`,
    playlistEmpty: () => $localize`This playlist has no audio file that you can play.`,
    added: (count: number) =>
        icu($localize`{count, plural, one {# track added to the queue.} other {# tracks added to the queue.}}`, {
            count,
        }),
    playNext: (count: number) =>
        icu($localize`{count, plural, one {# track plays next.} other {# tracks play next.}}`, { count }),
};
