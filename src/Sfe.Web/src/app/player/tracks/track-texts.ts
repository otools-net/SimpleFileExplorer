import { formatDuration } from '../../core/format';

/** The texts of a video's chapters, sound tracks, subtitles and markers in the player. */
export const trackTexts = {
    chapters: () => $localize`Chapters`,
    chaptersHint: () => $localize`Go to a chapter of the video.`,
    /** A chapter in the list: its number and its name ("3. The storm"), or only its number. */
    chapter: (number: number, title: string | null) =>
        title ? $localize`${number}:number:. ${title}:title:` : $localize`Chapter ${number}:number:`,
    chapterHint: (start: number) => $localize`Go to this chapter, at ${formatDuration(start)}:time:.`,
};
