import {
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    inject,
    input,
    OnInit,
    signal,
    untracked,
} from '@angular/core';
import { pressed } from '../../../keys/key-binding';
import { ControlsVisibility } from '../../../player/controls-visibility';
import { IconComponent } from '../../../shared/icon.component';
import { Slideshow } from './slideshow';
import { SlideshowHost } from './slideshow-host';
import { SLIDESHOW_KEYS } from './slideshow-key-bindings';
import { SLIDESHOW_INTERVALS, SlideshowSettings } from './slideshow-settings';

/** What a press on the stage leaves alone: the player's controls, messages and their links, buttons. */
const NOT_A_PAUSE = '.player, .viewer-message, a, button, input, select';

/**
 * The slideshow over the viewer, with its small control bar: pause, previous and next, the interval, shuffle, videos,
 * full screen and stop. The bar hides while it plays, as a video's controls do, and comes back on a move of the
 * mouse, a key or a tap; a tap or a click on the picture pauses or plays on. Loaded only when a slideshow starts
 * (`@defer` in the viewer). Keys: Space pauses, ← and → step, Esc and P stop (`handleKey`).
 */
@Component({
    selector: 'sfe-slideshow',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'slideshow',
        '[class.controls-visible]': 'controlsVisible()',
        '(document:pointermove)': '$event.pointerType === "mouse" && showControls()',
        '(document:fullscreenchange)': 'fullscreen.set(isFullscreen())',
    },
    templateUrl: './slideshow.component.html',
})
export class SlideshowComponent implements OnInit {
    readonly host = input.required<SlideshowHost>();

    protected readonly settings = new SlideshowSettings();
    protected readonly intervals = SLIDESHOW_INTERVALS;
    /** Made once the host is known. */
    private readonly show = signal<Slideshow | null>(null);
    protected readonly playing = computed(() => this.show()?.playing() ?? true);
    private readonly controls = new ControlsVisibility({
        paused: () => !this.playing(),
        menuOpen: () => false,
    });
    protected readonly controlsVisible = this.controls.visible;
    /** Element full screen exists here (not on an iPhone). */
    protected readonly fullscreenOffered = Boolean(document.fullscreenEnabled);
    protected readonly fullscreen = signal(false);
    private readonly destroyRef = inject(DestroyRef);

    constructor() {
        // The file shown changed, or the browser found it can't play the video: the interval starts over.
        effect(() => {
            this.host().item();
            this.host().unsupported();
            this.settings.interval();
            this.settings.videos();
            untracked(() => this.show()?.shown());
        });
    }

    ngOnInit(): void {
        const show = new Slideshow(this.host(), this.settings);
        this.show.set(show);
        show.shown();
        const stage = this.host().stage();
        const onStageClick = (event: MouseEvent): void => this.stageClick(event);
        stage.addEventListener('click', onStageClick);
        this.destroyRef.onDestroy(() => {
            stage.removeEventListener('click', onStageClick);
            show.destroy();
            this.controls.destroy();
            if (this.isFullscreen()) document.exitFullscreen().catch(() => {});
        });
        this.controls.show();
    }

    /** The slideshow's keys (`SLIDESHOW_KEYS`); false when `event` isn't one of them. */
    handleKey(event: KeyboardEvent): boolean {
        if (pressed(event, SLIDESHOW_KEYS.pause)) this.toggle();
        else if (pressed(event, SLIDESHOW_KEYS.previous)) this.step(-1);
        else if (pressed(event, SLIDESHOW_KEYS.next)) this.step(1);
        else if (pressed(event, SLIDESHOW_KEYS.stop)) this.host().stop();
        else return false;
        this.showControls();
        return true;
    }

    /** The video shown ended. */
    videoFinished(): void {
        this.show()?.videoFinished();
    }

    protected readonly showControls = (): void => this.controls.show();

    protected toggle(): void {
        this.show()?.toggle();
        this.controls.show();
    }

    protected step(direction: -1 | 1): void {
        void this.show()?.step(direction);
        this.controls.show();
    }

    protected setInterval(value: string): void {
        this.settings.setInterval(Number(value));
    }

    protected stop(): void {
        this.host().stop();
    }

    protected async toggleFullscreen(): Promise<void> {
        const dialog = this.host().stage().closest('dialog');
        try {
            if (this.isFullscreen()) await document.exitFullscreen();
            else await dialog?.requestFullscreen({ navigationUI: 'hide' });
        } catch {
            // Refused by the browser: the viewer stays as it is.
        }
    }

    protected isFullscreen(): boolean {
        const element = document.fullscreenElement;
        return Boolean(element && element === this.host().stage().closest('dialog'));
    }

    /** A tap or a click on the picture (not on the player's controls): pause, or play on. */
    private stageClick(event: MouseEvent): void {
        if ((event.target as Element).closest?.(NOT_A_PAUSE)) return;
        this.toggle();
    }
}
