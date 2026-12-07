import { computed, effect, inject, Signal, signal, untracked } from '@angular/core';
import { API_BASE } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { ToastService } from '../../core/feedback/toast.service';
import { baseName } from '../../core/paths';
import { MenuEntry } from '../../menus/context-menu';
import { PlayerSubtitles, SubtitleSource } from './player-subtitles';
import { languageName } from './track-names';
import { trackLabel, trackTexts as texts } from './track-texts';
import { VideoDetails } from './video-tracks.models';

/** Subtitles a player can show: a text track of the video, or a subtitle file beside it. */
interface SubtitleOption {
    key: string;
    label: string;
    source: SubtitleSource;
}

/** What the subtitle choice of a player needs from it. */
export interface SubtitleChoiceHost {
    /** The video, a file of the library. */
    path(): string | null;
    video(): HTMLVideoElement;
    /** Where the element's times start in the video (a conversion's offset), read as a signal. */
    offset(): number;
}

/**
 * The subtitles of a video in its player: the text tracks inside it (WebVTT from `videos/subtitles`) and the
 * subtitle files beside it, offered in the Audio and subtitles menu; off until one is chosen.
 */
export class SubtitleChoice {
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly shown: PlayerSubtitles;
    /** The key of the subtitles shown; null: none. */
    readonly chosen = signal<string | null>(null);

    readonly options = computed((): SubtitleOption[] => {
        const details = this.details();
        const path = this.host.path();
        if (!details || !path) return [];
        const tracks = details.subtitles
            .filter((track) => track.text)
            .map((track) => ({
                key: `track-${track.index}`,
                label: trackLabel(
                    [languageName(track.language), track.title, track.forced ? texts.forced() : null],
                    texts.subtitleTrack(track.index + 1),
                ),
                source: {
                    url: `${API_BASE}videos/subtitles?${new URLSearchParams({ path, track: String(track.index) })}`,
                    type: 'vtt' as const,
                },
            }));
        const files = details.subtitleFiles.map((file) => ({
            key: `file-${file}`,
            label: baseName(file),
            source: {
                url: this.config.links.file(file),
                type: /\.srt$/i.test(file) ? ('srt' as const) : ('vtt' as const),
            },
        }));
        return [...tracks, ...files];
    });

    constructor(
        private readonly details: Signal<VideoDetails | null>,
        private readonly host: SubtitleChoiceHost,
    ) {
        this.shown = new PlayerSubtitles(() => host.video());
        effect(() => {
            const offset = host.offset();
            untracked(() => this.shown.moveTo(offset));
        });
    }

    /** Subtitles off, then each option; the one shown checked. */
    entries(): MenuEntry[] {
        const options = this.options();
        if (!options.length) return [];
        const chosen = this.chosen();
        const off: MenuEntry = {
            id: 'subtitles-off',
            label: texts.subtitlesOff(),
            icon: chosen === null ? 'check' : 'close',
            title: texts.subtitlesOffHint(),
            group: 'subtitles',
            run: () => this.choose(null),
        };
        return [
            off,
            ...options.map((option) => ({
                id: `subtitles-${option.key}`,
                label: option.label,
                icon: option.key === chosen ? 'check' : 'subtitles',
                title: texts.subtitlesHint(),
                group: 'subtitles',
                run: () => this.choose(option),
            })),
        ];
    }

    private async choose(option: SubtitleOption | null): Promise<void> {
        this.chosen.set(option?.key ?? null);
        if (!option) {
            this.shown.hide();
            return;
        }
        const shown = await this.shown.show(
            option.source,
            untracked(() => this.host.offset()),
        );
        if (shown || this.chosen() !== option.key) return;
        this.chosen.set(null);
        this.toasts.error(texts.subtitlesFailed());
    }
}
