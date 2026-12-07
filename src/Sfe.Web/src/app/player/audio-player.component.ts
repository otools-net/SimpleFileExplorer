import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    ElementRef,
    inject,
    input,
    linkedSignal,
    output,
    signal,
    viewChild,
} from '@angular/core';
import { readPreference, writePreference } from '../core/browser/preferences';
import { MenuEntry } from '../menus/context-menu';
import { ContextMenu } from '../menus/context-menu.service';
import { OverflowItemDirective, OverflowMoreComponent, OverflowRowDirective } from '../menus/overflow-row';
import { IconComponent } from '../shared/icon.component';
import { audioOnlyTexts, audioTexts as texts } from './audio-player-texts';
import { MediaSessionLink } from './media-session';
import { loopEntry, seekEntry, speedEntry } from './player-menus';
import { PlayerKeyActions, runPlayerKey } from './player-keys';
import { SeekBar, SeekBarPreview, SeekSource } from './seek-bar';
import { MediaPlayback } from './playback/media-playback';
import { ResumeOfferComponent } from './playback/resume-offer.component';
import { LibraryItem } from '../core/models/models';
import { joinParts } from '../core/format';
import { AudioSound, soundOf, startFrom, useSound } from './audio-sound';
import { HandOver, handOverTexts } from './mini/hand-over';

const PLAY_NEXT_KEY = 'sfe.player.playNext';

/** An audio file has no frames to preview over its seek bar. */
const NO_PREVIEW: SeekBarPreview = { show: () => undefined, hide: () => undefined, fractionAt: () => 0 };

/**
 * The player of audio files, in the viewer: the file's name over its seek bar, then one row of controls (back and
 * forward by `seekStep` seconds, play, speed, loop, mute, volume), the same keys as the video player (Space or K,
 * J and L, M, R) and the same right-click entries, without what needs a picture (full screen, frames, cinema mode).
 * In the viewer (`listed`), Play next plays the next audio file of the listing when one ends (`playsNext`, remembered
 * by the browser), and the system's media controls (`MediaSessionLink`) skip to the previous or next one.
 * Its controls always show. The row stays on one line: what doesn't fit goes into its "⋯" menu (`sfeOverflowRow`),
 * the volume first. It shares the video player's parts that don't need a picture (`SeekBar`, `player-menus`,
 * `player-keys`) and its styles (`.player-row`, `.player-button`, `.player-seek`).
 */
@Component({
    selector: 'sfe-audio-player',
    imports: [IconComponent, OverflowRowDirective, OverflowItemDirective, OverflowMoreComponent, ResumeOfferComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'audio-player', tabindex: '-1', '[class.paused]': 'paused()' },
    templateUrl: './audio-player.component.html',
})
export class AudioPlayerComponent {
    readonly src = input.required<string>();
    readonly name = input('');
    readonly seekStep = input(10);
    /** Whether the file starts over at its end, until the loop button is pressed. */
    readonly loop = input(false);
    /** The viewer: it plays the next audio file at the end when Play next is on, and the system's buttons skip. */
    readonly listed = input(false);
    /** The file, for the account's playback: where it stopped, and reports of where it is (watched-and-resume.md). */
    readonly playbackOf = input<LibraryItem | null>(null);
    /** The mini player's queue (mini-player.md): the system's buttons skip, and it starts at `startAt`. */
    readonly queued = input(false);
    /** Where it starts, in seconds (0: where the account stopped, or the start). */
    readonly startAt = input(0);
    /** It starts playing by itself (not a queue kept from the last visit). */
    readonly autoplay = input(true);
    /** The volume, mute and speed that one track of the queue gives to the next one (changed as they change). */
    readonly sound = input<AudioSound | null>(null);
    /** The browser can't play the file. */
    readonly unsupported = output<void>();
    /** The file played to its end (not looping). */
    readonly finished = output<void>();
    /** The system's previous / next buttons (a headset, the lock screen), when `listed`. */
    readonly skip = output<-1 | 1>();

    private readonly audioRef = viewChild.required<ElementRef<HTMLAudioElement>>('audio');
    private readonly seekRef = viewChild.required<ElementRef<HTMLInputElement>>('seek');
    private readonly menu = inject(ContextMenu);

    /** What the file's tags say, when the index has read them (music-tags.md). */
    private readonly tags = computed(() => this.playbackOf()?.music ?? null);
    /** The title that the tags give, or the file's name. */
    protected readonly title = computed(() => this.tags()?.title || this.name());
    /** The artist (or the album's artist) and the album, under the title. */
    protected readonly byline = computed(() => {
        const tags = this.tags();
        return joinParts([tags?.artist ?? tags?.albumArtist, tags?.album], ' — ');
    });
    protected readonly texts = texts;
    protected readonly own = audioOnlyTexts;
    protected readonly paused = signal(true);
    protected readonly muted = signal(false);
    protected readonly volume = signal(1);
    protected readonly speed = signal(1);
    protected readonly looping = linkedSignal(() => this.loop());
    /** Play the next audio file of the listing at the end: on by default, remembered by this browser. */
    protected readonly playNext = signal(readPreference(PLAY_NEXT_KEY) !== '0');
    private readonly timeText = signal('0:00 / 0:00');
    /** The position and the length, apart. */
    protected readonly timeParts = computed(() => this.timeText().split(' / '));

    private readonly source: SeekSource = {
        length: () => (Number.isFinite(this.audio.duration) ? this.audio.duration : 0),
        currentTime: () => this.audio.currentTime,
        playback: () => ({ offset: 0 }),
        canSeekTo: () => true,
        seekTo: (seconds) => {
            this.audio.currentTime = Math.max(0, Math.min(seconds, this.source.length() || seconds));
        },
    };
    protected readonly kept = new MediaPlayback(
        this.playbackOf,
        () => this.startAt(),
        () => this.audio,
        this.source,
    );
    private readonly seekBar = new SeekBar({
        bar: () => this.seekRef().nativeElement,
        media: () => this.audio,
        source: this.source,
        preview: NO_PREVIEW,
        timeText: (text) => this.timeText.set(text),
        showControls: () => undefined,
    });
    /** What the player's keys run (no full screen, frame or cinema mode: F, S and C stay free). */
    private readonly actions: PlayerKeyActions = {
        speedMenuOpen: () => false,
        closeSpeedMenu: () => undefined,
        togglePlay: () => this.togglePlay(),
        stepSeek: (direction) => this.stepSeek(direction),
        toggleMute: () => this.toggleMute(),
        toggleLoop: () => this.toggleLoop(),
    };
    /** What the buttons that may leave the row are in its "⋯" menu. */
    protected readonly more = {
        back: (): MenuEntry => seekEntry(-1, this.seekStep(), () => this.stepSeek(-1), texts),
        forward: (): MenuEntry => seekEntry(1, this.seekStep(), () => this.stepSeek(1), texts),
        speed: (): MenuEntry => this.speedEntry(),
        loop: (): MenuEntry => loopEntry(this.looping(), true, () => this.toggleLoop(), texts),
        playNext: (): MenuEntry => ({
            id: 'playNext',
            label: this.own.playNext(),
            icon: 'play-next',
            title: this.own.playNextHint(this.playNext()),
            checked: this.playNext(),
            run: () => this.togglePlayNext(),
        }),
        handOver: (): MenuEntry => this.handOver.entry(this.playbackOf()),
    };
    /** The phone's lock screen, a headset's buttons and the media keys (`navigator.mediaSession`). */
    private readonly session = new MediaSessionLink(
        {
            title: () => this.title(),
            artist: () => this.tags()?.artist ?? this.tags()?.albumArtist ?? '',
            album: () => this.tags()?.album ?? '',
            play: () => void this.audio.play().catch(() => this.updatePlayState()),
            pause: () => this.audio.pause(),
            seekBy: (seconds) => this.source.seekTo(this.audio.currentTime + seconds),
            seekTo: (seconds) => this.source.seekTo(seconds),
            skip: (step) => {
                if (this.listed() || this.queued()) this.skip.emit(step);
            },
        },
        () => this.seekStep(),
    );

    /** In the viewer: the file goes on playing in the mini player while the person browses. */
    protected readonly handOver = new HandOver(() => this.currentTime());
    protected readonly handOverTexts = handOverTexts;

    constructor() {
        afterNextRender(() => {
            useSound(this.audio, this.sound());
            startFrom(this.audio, this.startAt());
            this.updateVolume();
            this.speed.set(this.audio.playbackRate);
            // Start playing right away; a browser that refuses autoplay leaves it paused.
            if (this.autoplay()) this.audio.play().catch(() => this.updatePlayState());
        });
        inject(DestroyRef).onDestroy(() => this.destroy());
    }

    /** The player's keys; true when the key was handled. */
    handleKey(event: KeyboardEvent): boolean {
        if (event.ctrlKey || event.metaKey || event.altKey) return false;
        return runPlayerKey(event.key.toLowerCase(), this.actions);
    }

    /** The player's part of a context menu (a right click on it): its controls, as entries, with their keys. */
    menuEntries(): MenuEntry[] {
        const paused = this.paused();
        const muted = this.muted();
        return [
            {
                id: 'play',
                label: texts.play(paused),
                icon: paused ? 'play' : 'pause',
                shortcut: 'K',
                title: texts.playHint(paused),
                run: () => this.togglePlay(),
            },
            this.speedEntry(),
            loopEntry(this.looping(), false, () => this.toggleLoop(), texts),
            {
                id: 'mute',
                label: texts.mute(muted),
                icon: muted ? 'volume' : 'muted',
                shortcut: 'M',
                title: texts.muteHint(muted),
                run: () => this.toggleMute(),
            },
            ...this.kept.menuEntries(),
            ...(this.listed() ? [this.handOver.entry(this.playbackOf())] : []),
        ];
    }

    /** The position, in seconds. */
    currentTime(): number {
        return this.audio.currentTime;
    }

    /** At its end, the next audio file of the listing should play (in the viewer, Play next on, not looping). */
    playsNext(): boolean {
        return this.listed() && this.playNext() && !this.looping();
    }

    togglePlay(): void {
        if (this.audio.paused || this.audio.ended) this.audio.play().catch(() => this.updatePlayState());
        else this.audio.pause();
    }

    protected stepSeek(direction: number): void {
        this.source.seekTo(this.audio.currentTime + direction * this.seekStep());
    }

    protected toggleLoop(): void {
        this.looping.update((on) => !on);
    }

    protected togglePlayNext(): void {
        this.playNext.update((on) => !on);
        writePreference(PLAY_NEXT_KEY, this.playNext() ? '1' : '0');
    }

    protected toggleMute(): void {
        this.audio.muted = !this.audio.muted;
    }

    /** The speed button: the rates, in the app's menu (a sheet on phones). */
    protected toggleSpeedMenu(button: HTMLElement): void {
        const entry = this.speedEntry();
        this.menu.toggle(
            {
                kind: 'overflow',
                key: `audio-speed:${this.src()}`,
                name: this.own.speedMenu(),
                entries: () => entry.submenu?.() ?? [],
            },
            button,
        );
    }

    protected setVolume(value: string): void {
        this.audio.volume = Math.max(0, Math.min(1, Number(value)));
        if (this.audio.volume > 0) this.audio.muted = false;
    }

    protected updateTime(): void {
        this.seekBar.draw();
        this.session.position(this.audio.duration, this.audio.currentTime, this.audio.playbackRate);
    }

    protected readonly onSeekInput = (): void => this.seekBar.input();
    protected readonly onSeekRelease = (event: Event): void => this.seekBar.release(event);

    protected updatePlayState(): void {
        const paused = this.audio.paused || this.audio.ended;
        if (!paused && this.paused()) this.session.take();
        this.paused.set(paused);
        this.session.playing(!paused);
    }

    protected updateVolume(): void {
        soundOf(this.audio, this.sound());
        this.muted.set(this.audio.muted || this.audio.volume === 0);
        this.volume.set(this.audio.muted ? 0 : this.audio.volume);
    }

    protected onEnded(): void {
        this.updatePlayState();
        if (!this.looping()) this.finished.emit();
    }

    private speedEntry(): MenuEntry {
        return speedEntry(
            () => this.speed(),
            (rate) => this.setSpeed(rate),
            texts,
        );
    }

    private setSpeed(rate: number): void {
        this.audio.playbackRate = rate;
        this.speed.set(rate);
        soundOf(this.audio, this.sound());
    }

    private get audio(): HTMLAudioElement {
        return this.audioRef().nativeElement;
    }

    private destroy(): void {
        this.session.release();
        const audio = this.audio;
        audio.pause();
        audio.removeAttribute('src');
        audio.load(); // stops the download
    }
}
