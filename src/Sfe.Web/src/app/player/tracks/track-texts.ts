import { formatDuration } from '../../core/format';

/** The texts of a video's chapters, sound tracks, subtitles and markers in the player. */
export const trackTexts = {
    chapters: () => $localize`Chapters`,
    chaptersHint: () => $localize`Go to a chapter of the video.`,
    /** A chapter in the list: its number and its name ("3. The storm"), or only its number. */
    chapter: (number: number, title: string | null) =>
        title ? $localize`${number}:number:. ${title}:title:` : $localize`Chapter ${number}:number:`,
    chapterHint: (start: number) => $localize`Go to this chapter, at ${formatDuration(start)}:time:.`,
    tracks: () => $localize`Audio and subtitles`,
    tracksHint: () => $localize`Choose the sound track and the subtitles of the video.`,
    /** A sound track with nothing known but its place among the sound tracks. */
    soundTrack: (number: number) => $localize`Sound track ${number}:number:`,
    soundTrackHint: () =>
        $localize`Play this sound track. To play another track than the file's default one, the server converts \
the video.`,
    /** Subtitles inside the video with nothing known but their place among the subtitle tracks. */
    subtitleTrack: (number: number) => $localize`Subtitles ${number}:number:`,
    /** Subtitles that only translate what isn't in the film's language (signs, a foreign scene). */
    forced: () => $localize`Forced`,
    subtitlesOff: () => $localize`Subtitles off`,
    subtitlesOffHint: () => $localize`Show no subtitles.`,
    subtitlesHint: () => $localize`Show these subtitles on the video.`,
    subtitlesFailed: () => $localize`Could not show the subtitles: the server could not read them.`,
};

/** A track's name in a list: what is known of it ("French · Commentary · stereo"), else `fallback`. */
export function trackLabel(parts: (string | null | undefined)[], fallback: string): string {
    const known = parts.filter((part): part is string => Boolean(part));
    return known.length ? known.join(' · ') : fallback;
}
