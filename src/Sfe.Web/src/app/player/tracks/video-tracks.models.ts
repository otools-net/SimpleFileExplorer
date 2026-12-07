/** A chapter of a video (`api/videos/tracks`). */
export interface VideoChapter {
    /** Seconds from the start. */
    start: number;
    end: number;
    title: string | null;
}

/** A sound track of a video; `index` counts the sound tracks from 0. */
export interface AudioTrack {
    index: number;
    codec: string;
    /** A language code (`eng`, `fre`); null when unknown. */
    language: string | null;
    title: string | null;
    /** `stereo`, `5.1(side)`…, when known. */
    channels: string | null;
    default: boolean;
}

/** A subtitle track of a video; `text` ones are given as WebVTT (`api/videos/subtitles`). */
export interface SubtitleTrack {
    index: number;
    codec: string;
    language: string | null;
    title: string | null;
    default: boolean;
    forced: boolean;
    text: boolean;
}

/** `api/videos/tracks`: what a player offers besides the pictures. */
export interface VideoDetails {
    duration: number | null;
    chapters: VideoChapter[];
    audio: AudioTrack[];
    subtitles: SubtitleTrack[];
    /** Subtitle files beside the video under its name (`Film.srt`), as library paths. */
    subtitleFiles: string[];
}

/** A marker of a video (`api/videos/markers`): the account's own, or shared with everyone. */
export interface VideoMarker {
    id: number;
    /** Seconds from the start. */
    seconds: number;
    label: string | null;
    shared: boolean;
    /** The account may rename, move and remove it. */
    editable: boolean;
}

/** A new marker. */
export interface VideoMarkerInput {
    path: string;
    seconds: number;
    label: string | null;
    shared: boolean;
}
