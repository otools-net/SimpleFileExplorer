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
import { canvasCheck } from '../core/browser/canvas-probe';

import { VideoStream } from '../core/config.service';
import { TrickplayManifest } from '../core/models/task.models';
import { LibraryItem } from '../core/models/models';
import { readPreference, writePreference } from '../core/browser/preferences';
import { MenuEntry } from '../menus/context-menu';
import { OverflowItemDirective, OverflowMoreComponent, OverflowRowDirective } from '../menus/overflow-row';
import { IconComponent } from '../shared/icon.component';
import { downloadFrame, frameFileName } from './frame-capture';
import { ControlsVisibility } from './controls-visibility';
import { FAST_RATE, PlayerGestures } from './player-gestures';
import {
    cinemaEntry,
    convertEntry,
    loopEntry,
    PlayerMenuActions,
    playerMenuEntries,
    saveFrameEntry,
    seekEntry,
    SPEEDS,
    speedEntry,
} from './player-menus';
import { PlayerFullscreen } from './player-fullscreen';
import { replayShow, PlayerHints } from './player-hints';
import { PlayerKeyActions, runPlayerKey } from './player-keys';
import { PlayerSource } from './player-source';
import { MediaPlayback } from './playback/media-playback';
import { ResumeOfferComponent } from './playback/resume-offer.component';
import { playerMinWidth } from './player-size';
import { playerTexts as texts } from './player-texts';
import { SeekBar } from './seek-bar';
import { SeekPreview } from './seek-preview';
import { inStreak, nextStreak, SeekStreak } from './seek-streak';

const CINEMA_KEY = 'sfe.player.cinema';

/**
 * Video player with custom controls: seek bar, back/forward buttons (`seekStep` seconds, Sfe:Player:SeekSeconds),
 * speed (its button opens the list of rates), loop (`loop` = its first state, Sfe:Player:Loop), mute, fullscreen and
 * screenshot (saves the current frame as a PNG named after `name`).
 * Touch: double-tap the left/right third to jump back/forward (keep tapping to jump further),
 * double-tap the middle to play/pause, single tap to show/hide the controls, hold the right third (1.5 s) to play at 2×
 * until the finger lifts (the speed button keeps the chosen rate, which comes back) (`PlayerGestures`).
 * Mouse: click plays/pauses, double-click toggles fullscreen.
 * `cinemaButton`: offers cinema mode (C), where the player spans the whole width, the video scaled up to it (as
 * YouTube's theater mode); the choice is remembered per browser (`sfe.player.cinema`).
 * The control row stays on one line: what doesn't fit goes into its "⋯" menu (`sfeOverflowRow`), and a small video is
 * shown at least as wide as the controls that stay (`--player-min-width`).
 * Hovering or dragging the seek bar shows the time there, and the frame once `setTrickplay` provided the trickplay
 * (`SeekPreview`).
 * `startAt`: position (seconds) to start from, e.g. where another player left off.
 * `stream`: the server's conversion of the video (`ConfigService.videoStream`), played when the browser can't play the
 * file (`PlayerSource`).
 */
@Component({
    selector: 'sfe-video-player',
    imports: [IconComponent, OverflowRowDirective, OverflowItemDirective, OverflowMoreComponent, ResumeOfferComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'player',
        tabindex: '-1',
        '[class.paused]': 'paused()',
        '[class.controls-visible]': 'controlsVisible()',
        '[class.waiting]': 'waiting()',
        '[class.fullscreen]': 'fullscreen()',
        '[class.fast]': 'fast()',
        '[class.cinema]': 'cinemaButton() && cinema()',
        '[style.--player-min-width]': "minWidth() + 'px'",
        '(pointermove)': '$event.pointerType === "mouse" && showControls()',
        '(document:fullscreenchange)': 'onFullscreenChange()',
        '(document:pointerdown)': 'closeSpeedMenu($event)',
    },
    templateUrl: './video-player.component.html',
})
export class VideoPlayerComponent {
    readonly src = input.required<string>();
    readonly name = input('video');
    readonly poster = input<string | null>(null);
    readonly seekStep = input(10);
    readonly startAt = input(0);
    /** Whether the video starts over at its end, until the loop button is pressed. */
    readonly loop = input(false);
    /** The server's conversion, when it offers one. */
    readonly stream = input<VideoStream | null>(null);
    /** Whether the player offers cinema mode (the viewer; the player page already fills its window). */
    readonly cinemaButton = input(false);
    /** The file, for the account's playback: where it stopped, and reports of where it is (watched-and-resume.md). */
    readonly playbackOf = input<LibraryItem | null>(null);
    /** The browser can't play the video; true when the server's conversion failed too. */
    readonly unsupported = output<boolean>();
    /** The video played to its end (not when it loops; `ended` would clash with the DOM event). */
    readonly finished = output();
    private readonly videoRef = viewChild.required<ElementRef<HTMLVideoElement>>('video');
    private readonly seekRef = viewChild.required<ElementRef<HTMLInputElement>>('seek');
    private readonly previewRef = viewChild.required<ElementRef<HTMLElement>>('preview');
    private readonly frameRef = viewChild.required<ElementRef<HTMLElement>>('frame');
    private readonly previewTimeRef = viewChild.required<ElementRef<HTMLElement>>('previewTime');
    private readonly flashRef = viewChild.required<ElementRef<HTMLElement>>('flash');
    private readonly hintBackRef = viewChild.required<ElementRef<HTMLElement>>('hintBack');
    private readonly hintForwardRef = viewChild.required<ElementRef<HTMLElement>>('hintForward');

    private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    /** "Save this frame" reads the canvas back: asked first (canvas-probe.ts). */
    private readonly canvasReadable = canvasCheck();

    protected readonly paused = signal(true);
    private readonly controls = new ControlsVisibility({
        paused: () => this.video.paused,
        menuOpen: () => this.speedMenu(),
    });
    protected readonly controlsVisible = this.controls.visible;
    protected readonly waiting = signal(false);
    protected readonly fullscreen = signal(false);
    private readonly screen = new PlayerFullscreen(this.host, () => this.video);
    protected readonly muted = signal(false);
    protected readonly speed = signal(1);
    protected readonly speedMenu = signal(false);
    private readonly gestures = new PlayerGestures({
        video: () => this.video,
        speed: () => this.speed(),
        inStreak: (direction, now) => inStreak(this.streak, direction, now),
        stepSeek: (direction, now) => this.stepSeek(direction, now),
        togglePlay: () => this.togglePlay(),
        toggleControls: () => this.controls.toggle(),
    });
    /** While a held finger plays the video at FAST_RATE. */
    protected readonly fast = this.gestures.fast;
    protected readonly fastRate = FAST_RATE;
    protected readonly speeds = SPEEDS;
    /** Room above the button, which the player clips: short players get the rates in two rows, then a scroll bar. */
    protected speedMenuHeight = 0;
    protected readonly looping = linkedSignal(() => this.loop());
    private readonly source: PlayerSource = new PlayerSource({
        video: () => this.video,
        src: () => this.src(),
        stream: () => this.stream(),
        startAt: () => this.startAt() || this.kept.from(),
        waiting: () => this.waiting.set(true),
        unsupported: (converted) => this.unsupported.emit(converted),
        timeChanged: () => this.updateTime(),
        playRefused: () => this.updatePlayState(),
    });
    protected readonly kept = new MediaPlayback(this.playbackOf, this.startAt, () => this.video, this.source);
    /** What the video element plays: the file, or the conversion from `offset` seconds into the video. */
    protected readonly playback = this.source.playback;
    private readonly timeText = signal('0:00 / 0:00');
    protected readonly texts = texts;
    /** Cinema mode: the player spans the whole width (when `cinemaButton`). */
    protected readonly cinema = signal(readPreference(CINEMA_KEY) === '1');

    /** What the buttons that may leave the row are in its "⋯" menu (on/off ones with a check mark). */
    protected readonly more = {
        back: (): MenuEntry => seekEntry(-1, this.seekStep(), () => this.stepSeek(-1)),
        forward: (): MenuEntry => seekEntry(1, this.seekStep(), () => this.stepSeek(1)),
        speed: (): MenuEntry =>
            speedEntry(
                () => this.speed(),
                (rate) => this.setSpeed(rate),
            ),
        convert: (): MenuEntry => convertEntry(() => void this.source.useStream()),
        loop: (): MenuEntry => loopEntry(this.looping(), true, () => this.toggleLoop()),
        saveFrame: (): MenuEntry => saveFrameEntry(() => this.saveFrame()),
        cinema: (): MenuEntry => cinemaEntry(this.cinema(), () => this.toggleCinema()),
    };

    /** While a run of seek taps is going on. */
    private streak: SeekStreak | null = null;
    private readonly hints = new PlayerHints();
    private readonly seekPreview = new SeekPreview({
        player: this.host,
        bar: () => this.seekRef().nativeElement,
        preview: () => this.previewRef().nativeElement,
        time: () => this.previewTimeRef().nativeElement,
        frame: () => this.frameRef().nativeElement,
    });
    private readonly seekBar = new SeekBar({
        bar: () => this.seekRef().nativeElement,
        media: () => this.video,
        source: this.source,
        preview: this.seekPreview,
        timeText: (text) => this.timeText.set(text),
        showControls: () => this.showControls(),
    });
    /** What the player's keys and its part of a context menu run. */
    private readonly actions: PlayerKeyActions & PlayerMenuActions = {
        speedMenuOpen: () => this.speedMenu(),
        closeSpeedMenu: () => this.speedMenu.set(false),
        togglePlay: () => this.togglePlay(),
        stepSeek: (direction) => this.stepSeek(direction),
        setSpeed: (rate) => this.setSpeed(rate),
        toggleFullscreen: () => void this.toggleFullscreen(),
        togglePictureInPicture: () => void this.screen.togglePictureInPicture(),
        toggleMute: () => this.toggleMute(),
        saveFrame: () => this.saveFrame(),
        toggleLoop: () => this.toggleLoop(),
        cinemaOffered: () => this.cinemaButton(),
        toggleCinema: () => this.toggleCinema(),
    };

    /** The position and the length, apart: the length leaves the row first when it is narrow. */
    protected readonly timeParts = computed(() => this.timeText().split(' / '));
    /**
     * Narrowest player showing the controls that never leave the row (play, mute, fullscreen, the "⋯" and the
     * position): a video smaller than that is letterboxed to it. The others go into the "⋯" menu when it is narrow.
     */
    protected readonly minWidth = computed(() => playerMinWidth(this.timeParts()[0]));

    constructor() {
        afterNextRender(() => {
            this.updateVolume();
            this.source.start();
            // Start playing right away; browsers that refuse autoplay leave it paused with the big play button.
            this.video.play().catch(() => this.updatePlayState());
        });
        inject(DestroyRef).onDestroy(() => this.destroy());
    }

    protected readonly showControls = (): void => this.controls.show();
    /** Touch handles single and double taps itself; the mouse uses click and dblclick. */
    protected readonly onTap = (event: PointerEvent): void => this.gestures.tap(event);
    /** A finger held on the right third of a playing video plays it at 2× after a moment. */
    protected readonly onPointerDown = (event: PointerEvent): void => this.gestures.pointerDown(event);
    protected readonly onPointerMove = (event: PointerEvent): void => this.gestures.pointerMove(event);
    /** Stops waiting for a hold, or ends one: back to the rate of the speed button. Returns whether one was on. */
    protected readonly endHold = (): boolean => this.gestures.endHold();
    /** Plays the server's conversion instead of the file, from where it is (or was to start). */
    protected readonly useStream = (): Promise<void> => this.source.useStream();
    /** The file can't be played: the server's conversion takes over when it offers one. */
    protected readonly failed = (): void => this.source.failed();
    protected readonly updateTime = (): void => this.seekBar.draw();
    /** Follows the bar while it is dragged; a conversion that didn't get there yet is asked when it is released. */
    protected readonly onSeekInput = (): void => this.seekBar.input();
    /** Hover with a mouse or pen; touch shows the preview while dragging (the input event). */
    protected readonly onSeekHover = (event: PointerEvent): void => this.seekBar.hover(event);
    protected readonly onSeekLeave = (): void => this.seekBar.leave();
    protected readonly endSeekPreview = (event: Event): void => this.seekBar.release(event);

    /** Player shortcuts; returns true when the key was handled. */
    handleKey(event: KeyboardEvent): boolean {
        if (event.ctrlKey || event.metaKey || event.altKey) return false;
        if (!runPlayerKey(event.key.toLowerCase(), this.actions)) return false;
        this.showControls();
        return true;
    }

    /** The player's part of a context menu (a right click on the video): its controls, as entries, with their keys. */
    menuEntries(): MenuEntry[] {
        const state = { paused: this.paused(), speed: () => this.speed(), looping: this.looping() };
        const shown = { ...state, muted: this.muted(), fullscreen: this.fullscreen() };
        return [...playerMenuEntries(shown, this.actions), ...this.kept.menuEntries()];
    }

    setTrickplay(info: TrickplayManifest | null, sheetUrl: (index: number) => string): void {
        this.seekPreview.setTrickplay(info, sheetUrl);
    }

    /** The position in the video, in seconds (a conversion's times start at its offset). */
    currentTime(): number {
        return this.source.currentTime();
    }

    focus(): void {
        this.host.focus();
    }

    protected togglePlay(): void {
        if (this.video.paused || this.video.ended) this.video.play().catch(() => {});
        else this.video.pause();
    }

    protected toggleLoop(): void {
        this.looping.update((on) => !on);
    }

    protected toggleCinema(): void {
        this.cinema.update((on) => !on);
        writePreference(CINEMA_KEY, this.cinema() ? '1' : '0');
    }

    protected toggleMute(): void {
        this.video.muted = !this.video.muted;
    }

    protected toggleSpeedMenu(): void {
        this.speedMenuHeight = Math.max(80, this.host.clientHeight - 64);
        this.speedMenu.update((open) => !open);
        this.showControls();
    }

    protected setSpeed(rate: number): void {
        this.video.playbackRate = rate;
        this.speed.set(rate);
        this.speedMenu.set(false);
        this.showControls();
    }

    /** A press anywhere but on the list or its button closes it. */
    protected closeSpeedMenu(event: Event): void {
        if (this.speedMenu() && !(event.target as Element).closest?.('.player-speed-wrap')) this.speedMenu.set(false);
    }

    /** Jumps one step; repeated taps on the same side within 700 ms add up ("−30 s"). */
    protected stepSeek(direction: number, now = performance.now()): void {
        const step = this.seekStep();
        this.streak = nextStreak(this.streak, direction, step, now);
        this.source.seekTo(this.currentTime() + direction * step);
        this.hints.show(
            (direction < 0 ? this.hintBackRef() : this.hintForwardRef()).nativeElement,
            texts.jumped(direction < 0 ? '−' : '+', this.streak.total),
        );
    }

    /** Downloads the frame on screen (`downloadFrame`), named after the video and the time, with a flash. */
    protected saveFrame(): void {
        if (!this.canvasReadable()) return;
        if (!downloadFrame(this.video, frameFileName(this.name(), this.currentTime()), this.host)) return;
        replayShow(this.flashRef().nativeElement);
    }

    protected toggleFullscreen(): Promise<void> {
        return this.screen.toggle();
    }

    protected onFullscreenChange(): void {
        this.fullscreen.set(this.screen.isOn());
        this.screen.changed();
    }

    protected onMetadata(): void {
        if (!this.source.loaded()) return;
        // Loaded again in fullscreen (a conversion from elsewhere), or its size known only now.
        this.screen.videoLoaded();
        this.updateTime();
    }

    protected onEnded(): void {
        this.source.ended(this.looping());
        this.updatePlayState();
        if (!this.looping()) this.finished.emit();
    }

    protected updatePlayState(): void {
        const paused = this.video.paused || this.video.ended;
        this.paused.set(paused);
        if (paused) this.showControls();
        else this.controls.scheduleHide();
    }

    protected updateVolume(): void {
        this.muted.set(this.video.muted || this.video.volume === 0);
    }

    /** Phones open a menu on a long press, which would interrupt the hold. */
    protected onContextMenu(event: Event): void {
        if (this.gestures.pointerType !== 'mouse') event.preventDefault();
    }

    // Taps also produce click/dblclick events, and older Safari doesn't say they came from a touch: the pointer type
    // is remembered from pointerdown instead.
    protected onClick(): void {
        if (this.gestures.pointerType !== 'mouse') return;
        this.togglePlay();
        this.showControls();
    }

    protected onDoubleClick(): void {
        if (this.gestures.pointerType === 'mouse') void this.toggleFullscreen();
    }

    private get video(): HTMLVideoElement {
        return this.videoRef().nativeElement;
    }

    private destroy(): void {
        this.controls.destroy();
        this.gestures.destroy();
        this.hints.destroy();
        this.screen.destroy();
        const video = this.video;
        video.pause();
        video.removeAttribute('src');
        video.load(); // stops the download
    }
}
