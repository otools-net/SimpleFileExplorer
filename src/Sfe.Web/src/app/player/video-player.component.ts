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
    speedEntry,
} from './player-menus';
import { PlayerFullscreen } from './player-fullscreen';
import { PlayerSpeed } from './player-speed';
import { replayShow, PlayerHints } from './player-hints';
import { PlayerKeyActions, runPlayerKey, typingIn } from './player-keys';
import { PlayerShape } from './player-shape';
import { PlayerSource } from './player-source';
import { MediaPlayback } from './playback/media-playback';
import { ResumeOfferComponent } from './playback/resume-offer.component';
import { playerMinWidth } from './player-size';
import { playerTexts as texts } from './player-texts';
import { SeekBar } from './seek-bar';
import { SeekPreview } from './seek-preview';
import { inStreak, nextStreak, SeekStreak } from './seek-streak';
import { MarkerPanelComponent } from './tracks/marker-panel.component';
import { PlayerTracks } from './tracks/player-tracks';
import { SeekMarksComponent } from './tracks/seek-marks.component';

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
    imports: [
        IconComponent,
        OverflowRowDirective,
        OverflowItemDirective,
        OverflowMoreComponent,
        ResumeOfferComponent,
        SeekMarksComponent,
        MarkerPanelComponent,
    ],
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
        '[class.shaped]': 'shape.size() !== null',
        '[style.--video-w]': 'shape.size()?.width',
        '[style.--video-h]': 'shape.size()?.height',
        '(pointermove)': '$event.pointerType === "mouse" && showControls()',
        '(document:fullscreenchange)': 'onFullscreenChange()',
        '(document:pointerdown)': 'speed.closeOutside($event)',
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
        menuOpen: () => this.speed.menuOpen(),
    });
    protected readonly controlsVisible = this.controls.visible;
    protected readonly waiting = signal(false);
    /** The video's shape, known before it loads and kept through each load: its box never shrinks meanwhile. */
    protected readonly shape = new PlayerShape(this.playbackOf);
    protected readonly fullscreen = signal(false);
    private readonly screen = new PlayerFullscreen(this.host, () => this.video);
    protected readonly muted = signal(false);
    protected readonly speed = new PlayerSpeed({
        video: () => this.video,
        player: this.host,
        showControls: () => this.showControls(),
    });
    /** Taps, holds and clicks on the picture. */
    protected readonly gestures = new PlayerGestures({
        video: () => this.video,
        speed: () => this.speed.rate(),
        inStreak: (direction, now) => inStreak(this.streak, direction, now),
        stepSeek: (direction, now) => this.stepSeek(direction, now),
        togglePlay: () => this.togglePlay(),
        toggleControls: () => this.controls.toggle(),
        showControls: () => this.showControls(),
        toggleFullscreen: () => void this.toggleFullscreen(),
    });
    /** While a held finger plays the video at FAST_RATE. */
    protected readonly fast = this.gestures.fast;
    protected readonly fastRate = FAST_RATE;
    protected readonly looping = linkedSignal(() => this.loop());
    private readonly source: PlayerSource = new PlayerSource({
        video: () => this.video,
        src: () => this.src(),
        stream: () => this.stream(),
        startAt: () => this.startAt() || this.kept.from(),
        audio: () => this.tracks.audioToPlay(),
        waiting: () => this.waiting.set(true),
        unsupported: (converted) => this.unsupported.emit(converted),
        timeChanged: () => this.updateTime(),
        playRefused: () => this.updatePlayState(),
    });
    protected readonly kept = new MediaPlayback(this.playbackOf, this.startAt, () => this.video, this.source);
    /** The video's chapters and tracks, for a file of the library (video-tracks.md). */
    protected readonly tracks = new PlayerTracks({
        path: () => this.playbackOf()?.path ?? null,
        currentTime: () => this.currentTime(),
        seekTo: (seconds) => this.source.seekTo(seconds),
        canConvert: () => Boolean(this.stream()),
        changeAudio: () => this.source.changeAudio(),
        video: () => this.video,
        offset: () => this.source.playback().offset,
    });
    /** The video's markers and the A-B loop (video-markers.md). */
    protected readonly markers = this.tracks.markers;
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
                () => this.speed.rate(),
                (rate) => this.speed.set(rate),
            ),
        convert: (): MenuEntry => convertEntry(() => void this.source.useStream()),
        loop: (): MenuEntry => loopEntry(this.looping(), true, () => this.toggleLoop()),
        saveFrame: (): MenuEntry => saveFrameEntry(() => this.saveFrame()),
        cinema: (): MenuEntry => cinemaEntry(this.cinema(), () => this.toggleCinema()),
        chapters: (): MenuEntry => this.tracks.chaptersEntry(),
        tracks: (): MenuEntry => this.tracks.tracksEntry(),
        markers: (): MenuEntry => this.markers.entry(),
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
        caption: (seconds) => this.tracks.chapterName(seconds),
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
        speedMenuOpen: () => this.speed.menuOpen(),
        closeSpeedMenu: () => this.speed.menuOpen.set(false),
        togglePlay: () => this.togglePlay(),
        stepSeek: (direction) => this.stepSeek(direction),
        setSpeed: (rate) => this.speed.set(rate),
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
    /** Plays the server's conversion instead of the file, from where it is (or was to start). */
    protected readonly useStream = (): Promise<void> => this.source.useStream();
    /** The file can't be played: the server's conversion takes over when it offers one. */
    protected readonly failed = (): void => this.source.failed();
    protected readonly updateTime = (): void => {
        this.seekBar.draw();
        this.tracks.length.set(this.source.length());
        this.markers.timeChanged(this.currentTime());
    };
    /** Follows the bar while it is dragged; a conversion that didn't get there yet is asked when it is released. */
    protected readonly onSeekInput = (): void => this.seekBar.input();
    /** Hover with a mouse or pen; touch shows the preview while dragging (the input event). */
    protected readonly onSeekHover = (event: PointerEvent): void => this.seekBar.hover(event);
    protected readonly onSeekLeave = (): void => this.seekBar.leave();
    protected readonly endSeekPreview = (event: Event): void => this.seekBar.release(event);

    /** Player shortcuts; returns true when the key was handled. */
    handleKey(event: KeyboardEvent): boolean {
        if (event.ctrlKey || event.metaKey || event.altKey || typingIn(event)) return false;
        if (!runPlayerKey(event.key.toLowerCase(), this.actions)) return false;
        this.showControls();
        return true;
    }

    /** The player's part of a context menu (a right click on the video): its controls, as entries, with their keys. */
    menuEntries(): MenuEntry[] {
        const state = { paused: this.paused(), speed: () => this.speed.rate(), looping: this.looping() };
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
        this.shape.loaded(this.video);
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
