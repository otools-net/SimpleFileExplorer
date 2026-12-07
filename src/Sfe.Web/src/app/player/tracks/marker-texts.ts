import { formatDuration } from '../../core/format';

/** The texts of the Markers panel of the video player: markers and the A-B loop. */
export const markerTexts = {
    markers: () => $localize`Markers`,
    markersHint: () => $localize`Mark moments of the video, and play a part of it again and again.`,
    close: () => $localize`Close`,
    labelPlaceholder: (seconds: number) => $localize`Name of the marker at ${formatDuration(seconds)}:time:`,
    addOwn: () => $localize`Add for me`,
    addOwnHint: () => $localize`Mark this moment of the video. Only you see this marker.`,
    addShared: () => $localize`Add for everyone`,
    addSharedHint: () => $localize`Mark this moment of the video for everyone who can see the video.`,
    none: () => $localize`No markers yet.`,
    /** A marker in the list: its time, then its name. */
    marker: (seconds: number, label: string | null) =>
        label ? `${formatDuration(seconds)} · ${label}` : formatDuration(seconds),
    goHint: () => $localize`Go to this moment.`,
    shared: () => $localize`Everyone sees this marker.`,
    remove: () => $localize`Remove`,
    removeHint: () => $localize`Remove this marker.`,
    loop: () => $localize`Loop from A to B`,
    loopStart: () => $localize`A`,
    loopStartHint: () => $localize`Start the loop where the video is now.`,
    loopEnd: () => $localize`B`,
    loopEndHint: () => $localize`End the loop where the video is now: the video then goes back to A each time.`,
    clearLoop: () => $localize`Stop looping`,
    clearLoopHint: () => $localize`Play the video on past B again.`,
    loopState: (start: number | null, end: number | null) =>
        start === null && end === null
            ? $localize`Set A, then B, to play that part again and again.`
            : $localize`From ${moment(start)}:start: to ${moment(end)}:end:`,
    addFailed: (reason: string) => $localize`Could not add the marker: ${reason}:reason:`,
    removeFailed: (reason: string) => $localize`Could not remove the marker: ${reason}:reason:`,
};

/** A time of the loop, or "…" while it isn't set. */
function moment(seconds: number | null): string {
    return seconds === null ? '…' : formatDuration(seconds);
}
