import { afterNextRender, computed, DestroyRef, inject, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { ContextMenu, MenuEntry } from '../../menus/context-menu';
import { PlayerMarkers } from './player-markers';
import { SubtitleChoice } from './subtitle-choice';
import { languageName } from './track-names';
import { trackLabel, trackTexts as texts } from './track-texts';
import { VideoChapter, VideoDetails } from './video-tracks.models';

/** What the chapters and tracks of a player need from it. */
export interface PlayerTracksHost {
    /** The video, when it is a file of the library (not a connection's, an archive's or a share's). */
    path(): string | null;
    /** Where the player is, in seconds. */
    currentTime(): number;
    seekTo(seconds: number): void;
    /** The server can convert the video (`VideoStream`): only a conversion plays another sound track. */
    canConvert(): boolean;
    /** Plays the sound track now chosen (`audioToPlay`). */
    changeAudio(): void;
    video(): HTMLVideoElement;
    /** Where the element's times start in the video (a conversion's offset), read as a signal. */
    offset(): number;
}

/**
 * The chapters and tracks of the video a player shows (agents/docs/features/video-tracks.md), asked of the server
 * once the player is shown; nothing for files outside the library. Made in the player's injection context.
 */
export class PlayerTracks {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly menu = inject(ContextMenu);
    private readonly aborted = new AbortController();
    /** The texts of the buttons, for the player's template. */
    readonly texts = texts;

    /** What the server said of the video; null until it answered, or when it has nothing to say. */
    readonly details = signal<VideoDetails | null>(null);
    readonly chapters = computed(() => this.details()?.chapters ?? []);
    /** The video's length in seconds, set by the player as it learns it; 0 while unknown. */
    readonly length = signal(0);
    readonly audio = computed(() => this.details()?.audio ?? []);
    /** The sound track picked in the menu; null: the file's own choice (its default track). */
    private readonly audioChosen = signal<number | null>(null);
    /**
     * The sound track to play: the one picked, else the one the file marks as default, else the first; null while
     * the tracks aren't known (the server plays the first).
     */
    readonly audioToPlay = computed((): number | null => {
        const audio = this.audio();
        if (!audio.length) return null;
        return this.audioChosen() ?? audio.find((track) => track.default)?.index ?? 0;
    });
    /** Only a conversion plays another sound track. */
    private readonly audioChoice = computed(() => this.audio().length > 1 && this.host.canConvert());
    readonly subtitles: SubtitleChoice;
    /** The video's markers and the A-B loop. */
    readonly markers: PlayerMarkers;
    /** Audio and subtitles: offered when there is a choice to make. */
    readonly hasChoices = computed(() => this.audioChoice() || this.subtitles.options().length > 0);

    constructor(private readonly host: PlayerTracksHost) {
        this.subtitles = new SubtitleChoice(this.details, host);
        this.markers = new PlayerMarkers(host);
        afterNextRender(() => void this.load());
        inject(DestroyRef).onDestroy(() => this.aborted.abort());
    }

    /** The chapter playing at `seconds`; null before the first one, or without chapters. */
    chapterAt(seconds: number): VideoChapter | null {
        return chapterAt(this.chapters(), seconds);
    }

    /** The name of the chapter at `seconds`, for the seek bar's preview. */
    chapterName(seconds: number): string | null {
        const chapters = this.chapters();
        const chapter = chapterAt(chapters, seconds);
        return chapter ? texts.chapter(chapters.indexOf(chapter) + 1, chapter.title) : null;
    }

    /** Chapters › each chapter, the one playing checked; a click goes to its start. */
    chaptersEntry(): MenuEntry {
        return {
            id: 'chapters',
            label: texts.chapters(),
            icon: 'list',
            title: texts.chaptersHint(),
            submenu: () => this.chapterEntries(),
        };
    }

    /**
     * Audio and subtitles › the sound tracks (when the server can convert the video), the one playing checked, then
     * the subtitles.
     */
    tracksEntry(): MenuEntry {
        return {
            id: 'tracks',
            label: texts.tracks(),
            icon: 'subtitles',
            title: texts.tracksHint(),
            submenu: () => [...this.audioEntries(), ...this.subtitles.entries()],
        };
    }

    private audioEntries(): MenuEntry[] {
        if (!this.audioChoice()) return [];
        const playing = this.audioToPlay();
        return this.audio().map((track) => ({
            id: `audio-${track.index}`,
            label: trackLabel(
                [languageName(track.language), track.title, track.channels],
                texts.soundTrack(track.index + 1),
            ),
            icon: track.index === playing ? 'check' : 'audio',
            title: texts.soundTrackHint(),
            group: 'audio',
            run: () => this.chooseAudio(track.index),
        }));
    }

    private chooseAudio(index: number): void {
        if (index === this.audioToPlay()) return;
        this.audioChosen.set(index);
        this.host.changeAudio();
    }

    /** Opens (or closes) the list of an entry with a submenu (`chaptersEntry`…) under its button. */
    toggleMenu(entry: MenuEntry, trigger: HTMLElement): void {
        const entries = entry.submenu ?? (() => []);
        this.menu.toggle({ kind: 'overflow', key: `player-${entry.id}`, name: entry.label, entries }, trigger);
    }

    chapterEntries(): MenuEntry[] {
        const chapters = this.chapters();
        const playing = this.chapterAt(this.host.currentTime());
        return chapters.map((chapter, index) => ({
            id: `chapter-${index}`,
            label: texts.chapter(index + 1, chapter.title),
            icon: chapter === playing ? 'check' : 'play',
            title: texts.chapterHint(chapter.start),
            run: () => this.host.seekTo(chapter.start),
        }));
    }

    private async load(): Promise<void> {
        const path = this.host.path();
        if (!path || this.config.place()) return;
        try {
            this.details.set((await this.api.videoTracks(path, this.aborted.signal)) ?? null);
        } catch {
            // Not a video the server knows, or no longer there: the player plays without chapters or tracks.
        }
    }
}

/** The last chapter that starts at or before `seconds`. */
export function chapterAt(chapters: readonly VideoChapter[], seconds: number): VideoChapter | null {
    let found: VideoChapter | null = null;
    for (const chapter of chapters) {
        if (chapter.start > seconds + 0.01) break;
        found = chapter;
    }
    return found;
}
