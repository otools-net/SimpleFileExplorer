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
import { MenuEntry } from '../menus/context-menu';
import { ContextMenu } from '../menus/context-menu.service';
import { OverflowItemDirective, OverflowMoreComponent, OverflowRowDirective } from '../menus/overflow-row';
import { IconComponent } from '../shared/icon.component';
import { audioOnlyTexts, audioTexts as texts } from './audio-player-texts';
import { loopEntry, seekEntry, speedEntry } from './player-menus';
import { PlayerKeyActions, runPlayerKey } from './player-keys';
import { SeekBar, SeekBarPreview, SeekSource } from './seek-bar';

/** An audio file has no frames to preview over its seek bar. */
const NO_PREVIEW: SeekBarPreview = { show: () => undefined, hide: () => undefined, fractionAt: () => 0 };

/**
 * The player of audio files, in the viewer: the file's name over its seek bar, then one row of controls (back and
 * forward by `seekStep` seconds, play, speed, loop, mute, volume), the same keys as the video player (Space or K,
 * J and L, M, R) and the same right-click entries, without what needs a picture (full screen, frames, cinema mode).
 * Its controls always show. The row stays on one line: what doesn't fit goes into its "⋯" menu (`sfeOverflowRow`),
 * the volume first. It shares the video player's parts that don't need a picture (`SeekBar`, `player-menus`,
 * `player-keys`) and its styles (`.player-row`, `.player-button`, `.player-seek`).
 */
@Component({
    selector: 'sfe-audio-player',
    imports: [IconComponent, OverflowRowDirective, OverflowItemDirective, OverflowMoreComponent],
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
    /** The browser can't play the file. */
    readonly unsupported = output<void>();
    /** The file played to its end (not looping). */
    readonly finished = output<void>();

    private readonly audioRef = viewChild.required<ElementRef<HTMLAudioElement>>('audio');
    private readonly seekRef = viewChild.required<ElementRef<HTMLInputElement>>('seek');
    private readonly menu = inject(ContextMenu);

    protected readonly texts = texts;
    protected readonly own = audioOnlyTexts;
    protected readonly paused = signal(true);
    protected readonly muted = signal(false);
    protected readonly volume = signal(1);
    protected readonly speed = signal(1);
    protected readonly looping = linkedSignal(() => this.loop());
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
    };

    constructor() {
        afterNextRender(() => {
            this.updateVolume();
            // Start playing right away; a browser that refuses autoplay leaves it paused.
            this.audio.play().catch(() => this.updatePlayState());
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
        ];
    }

    /** The position, in seconds. */
    currentTime(): number {
        return this.audio.currentTime;
    }

    protected togglePlay(): void {
        if (this.audio.paused || this.audio.ended) this.audio.play().catch(() => this.updatePlayState());
        else this.audio.pause();
    }

    protected stepSeek(direction: number): void {
        this.source.seekTo(this.audio.currentTime + direction * this.seekStep());
    }

    protected toggleLoop(): void {
        this.looping.update((on) => !on);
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

    protected readonly updateTime = (): void => this.seekBar.draw();
    protected readonly onSeekInput = (): void => this.seekBar.input();
    protected readonly onSeekRelease = (event: Event): void => this.seekBar.release(event);

    protected updatePlayState(): void {
        this.paused.set(this.audio.paused || this.audio.ended);
    }

    protected updateVolume(): void {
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
    }

    private get audio(): HTMLAudioElement {
        return this.audioRef().nativeElement;
    }

    private destroy(): void {
        const audio = this.audio;
        audio.pause();
        audio.removeAttribute('src');
        audio.load(); // stops the download
    }
}
