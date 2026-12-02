import { InjectionToken } from '@angular/core';

/** What Ruffle reads from the movie's header. */
export interface FlashMetadata {
    readonly width: number;
    readonly height: number;
    readonly frameRate: number;
    readonly numFrames: number;
    readonly swfVersion: number;
    readonly isActionScript3: boolean;
    readonly backgroundColor: string | null;
}

export interface FlashEvents {
    metadata(metadata: FlashMetadata): void;
    /** The movie plays or is paused (from the view's buttons, or Ruffle's own menu). */
    state(playing: boolean): void;
    /** Esc pressed inside the movie (frames keep their keys). */
    escape(): void;
}

export interface FlashHandle {
    play(): void;
    pause(): void;
    /** 0–1. */
    setVolume(volume: number): void;
    /** Plays the movie again from its start. */
    restart(): void;
    /** The movie takes the keyboard. */
    focus(): void;
    readonly frame: HTMLIFrameElement;
    destroy(): void;
}

/**
 * Plays the movie at `url` (an app's flash link, absolute) in a new frame inside `container`; resolves once Ruffle
 * has it, rejects when it can't.
 */
export type FlashLoader = (
    container: HTMLElement,
    url: string,
    volume: number,
    events: FlashEvents,
) => Promise<FlashHandle>;

/** Ruffle and its frame: replaced in the tests (jsdom runs no WebAssembly). */
export const FLASH_LOADER = new InjectionToken<FlashLoader>('FLASH_LOADER', {
    providedIn: 'root',
    factory: () => openFlash,
});

/** Ruffle and the movie may take this long to arrive (the WebAssembly is ~5 MB the first time). */
export const LOAD_TIMEOUT_MS = 120_000;

/**
 * The frame's page (`flash/player.html`): sandboxed without `allow-same-origin` (the server's policy says so too), so
 * it has no origin: neither Ruffle nor a movie can send the session's cookie or reach this page.
 */
export function createFrame(): HTMLIFrameElement {
    const frame = document.createElement('iframe');
    frame.className = 'flash-frame';
    frame.setAttribute('sandbox', 'allow-scripts allow-pointer-lock');
    frame.setAttribute('allow', 'autoplay; fullscreen');
    frame.setAttribute('referrerpolicy', 'no-referrer');
    frame.title = $localize`Flash movie`;
    frame.src = new URL('flash/player.html', document.baseURI).href;
    return frame;
}

/** The frame's messages, from that frame only (its origin is "null": the source tells it apart). */
export const openFlash: FlashLoader = (container, url, volume, events) =>
    new Promise<FlashHandle>((resolve, reject) =>
        new FlashFrame(url, volume, events, { resolve, reject }).open(container),
    );

/** How the promise of openFlash ends. */
interface Settle {
    resolve(handle: FlashHandle): void;
    reject(error: Error): void;
}

/** One movie's frame and its messages, until Ruffle has the movie (or fails) and then while it plays. */
class FlashFrame implements FlashHandle {
    readonly frame = createFrame();
    private settled = false;
    private readonly timeout = setTimeout(
        () => this.fail(new Error($localize`Ruffle didn't start in time`)),
        LOAD_TIMEOUT_MS,
    );

    constructor(
        private readonly url: string,
        private readonly volume: number,
        private readonly events: FlashEvents,
        private readonly settle: Settle,
    ) {}

    open(container: HTMLElement): void {
        window.addEventListener('message', this.listener);
        container.appendChild(this.frame);
    }

    play(): void {
        this.send({ type: 'play' });
    }

    pause(): void {
        this.send({ type: 'pause' });
    }

    setVolume(value: number): void {
        this.send({ type: 'volume', value });
    }

    restart(): void {
        this.send({ type: 'load', url: this.url, volume: this.volume });
    }

    focus(): void {
        this.frame.focus();
        this.send({ type: 'focus' });
    }

    destroy(): void {
        clearTimeout(this.timeout);
        window.removeEventListener('message', this.listener);
        // Removed at once: the movie's sound stops with it.
        this.frame.remove();
    }

    private readonly listener = (event: MessageEvent) => this.onMessage(event);

    private send(message: object): void {
        this.frame.contentWindow?.postMessage(message, '*');
    }

    private fail(error: Error): void {
        if (this.settled) return;
        this.settled = true;
        this.destroy();
        this.settle.reject(error);
    }

    private loaded(): void {
        if (this.settled) return;
        this.settled = true;
        clearTimeout(this.timeout);
        this.settle.resolve(this);
    }

    private onMessage(event: MessageEvent): void {
        if (event.source !== this.frame.contentWindow || !event.data || typeof event.data !== 'object') return;
        const message = event.data as { type?: unknown; [key: string]: unknown };
        switch (message.type) {
            case 'ready':
                this.restart();
                break;
            case 'loaded':
                this.loaded();
                break;
            case 'failed':
                this.fail(new Error(String(message['message'] ?? $localize`Ruffle couldn't play it`)));
                break;
            case 'metadata':
                this.events.metadata(message['metadata'] as FlashMetadata);
                break;
            case 'state':
                this.events.state(message['playing'] === true);
                break;
            case 'key':
                if (message['key'] === 'Escape') this.events.escape();
                break;
        }
    }
}
