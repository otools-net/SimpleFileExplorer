import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { fakeCanvases, setMediaQuery, settle } from '../../testing/fakes';
import { ToastService } from '../core/feedback/toast.service';
import { VideoStream } from '../core/config.service';
import { StreamProbe } from '../core/models/config.models';
import { By } from '@angular/platform-browser';
import { ContextMenuComponent } from '../menus/context-menu';
import { OverflowRowDirective } from '../menus/overflow-row';
import { VideoPlayerComponent } from './video-player.component';

describe('VideoPlayerComponent', () => {
    @Component({
        imports: [VideoPlayerComponent],
        template: `<sfe-video-player src="api/v1/files/raw?path=clip.webm" [loop]="loop()" />`,
    })
    class Host {
        readonly loop = signal(false);
    }

    let fixture: ComponentFixture<Host>;

    const video = () => fixture.nativeElement.querySelector('video') as HTMLVideoElement;
    const loopButton = () => fixture.nativeElement.querySelector('.player-toggle') as HTMLButtonElement;
    const player = () => fixture.debugElement.children[0].componentInstance as VideoPlayerComponent;

    async function create(loop: boolean): Promise<void> {
        fixture = TestBed.createComponent(Host);
        fixture.componentInstance.loop.set(loop);
        await settle();
    }

    beforeEach(() => {
        // jsdom doesn't play media.
        vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
        vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
        vi.spyOn(HTMLMediaElement.prototype, 'load').mockImplementation(() => {});
    });

    afterEach(() => {
        vi.unstubAllGlobals();
        TestBed.resetTestingModule(); // destroys the players while the media methods are still stubbed
        vi.restoreAllMocks();
    });

    it('starts with the loop given by the settings', async () => {
        await create(false);
        expect(video().loop).toBe(false);
        expect(loopButton().getAttribute('aria-pressed')).toBe('false');
        expect(loopButton().title).toBe('Play the video again from the start each time it ends (R).');

        await create(true);
        expect(video().loop).toBe(true);
        expect(loopButton().classList).toContain('on');
        expect(loopButton().getAttribute('aria-pressed')).toBe('true');
        expect(loopButton().title).toBe('Stop playing the video again when it ends (R).');
    });

    it('toggles the loop with its button', async () => {
        await create(false);
        loopButton().click();
        await settle();
        expect(video().loop).toBe(true);
        expect(loopButton().classList).toContain('on');

        loopButton().click();
        await settle();
        expect(video().loop).toBe(false);
        expect(loopButton().classList).not.toContain('on');
    });

    it('gives its controls to a context menu: play, speed, loop, mute, frame, full screen', async () => {
        await create(false);
        const entries = () => player().menuEntries();
        const entry = (id: string) => entries().find((e) => e.id === id)!;

        expect(entries().map((e) => e.id)).toEqual(['play', 'speed', 'loop', 'mute', 'saveFrame', 'fullscreen']);
        expect(entry('play')).toMatchObject({ label: 'Play', shortcut: 'K' });
        entry('play').run!();
        expect(HTMLMediaElement.prototype.play).toHaveBeenCalled();

        entry('loop').run!();
        await settle();
        expect(video().loop).toBe(true);
        expect(entry('loop').label).toBe('Stop looping');

        const rates = entry('speed').submenu!();
        expect(rates.map((rate) => rate.label)).toEqual(['0.5×', '0.75×', '1×', '1.25×', '1.5×', '2×']);
        expect(rates[2].icon).toBe('check');
        rates[4].run!();
        expect(video().playbackRate).toBe(1.5);
        expect(entry('speed').label).toBe('Speed: 1.5×');
    });

    describe('playback speed', () => {
        const speedButton = () => fixture.nativeElement.querySelector('.player-speed') as HTMLButtonElement;
        const menu = () => fixture.nativeElement.querySelector('.player-speed-menu') as HTMLElement | null;
        const rates = () => Array.from(menu()!.querySelectorAll('button'));

        it('lists every rate when its button is clicked, the current one marked', async () => {
            await create(false);
            expect(menu()).toBeNull();

            speedButton().click();
            await settle();
            expect(rates().map((rate) => rate.textContent)).toEqual(['0.5×', '0.75×', '1×', '1.25×', '1.5×', '2×']);
            expect(
                rates()
                    .filter((rate) => rate.classList.contains('on'))
                    .map((rate) => rate.textContent),
            ).toEqual(['1×']);
            expect(speedButton().getAttribute('aria-expanded')).toBe('true');
        });

        it('puts the rates in rows when the player is too short for a column', async () => {
            await create(false);
            const host = fixture.nativeElement.querySelector('sfe-video-player') as HTMLElement;
            Object.defineProperty(host, 'clientHeight', { configurable: true, value: 400 });
            speedButton().click();
            await settle();
            expect(menu()!.classList).not.toContain('wide');
            expect(menu()!.style.maxHeight).toBe('336px');

            speedButton().click();
            Object.defineProperty(host, 'clientHeight', { configurable: true, value: 150 });
            speedButton().click();
            await settle();
            expect(menu()!.classList).toContain('wide');
        });

        it('plays at the rate picked and closes the list', async () => {
            await create(false);
            speedButton().click();
            await settle();
            rates()[4].click();
            await settle();

            expect(video().playbackRate).toBe(1.5);
            expect(speedButton().textContent).toBe('1.5×');
            expect(menu()).toBeNull();

            speedButton().click();
            await settle();
            expect(menu()!.querySelector('.on')!.textContent).toBe('1.5×');
        });

        it('is a phone sheet over a backdrop that closes it', async () => {
            await create(false);
            speedButton().click();
            await settle();

            expect(menu()!.classList).toContain('phone-sheet');
            fixture.nativeElement.querySelector('.player-speed-wrap .sheet-backdrop').click();
            await settle();
            expect(menu()).toBeNull();
        });

        it('closes on a press elsewhere, on Escape and on its button', async () => {
            await create(false);
            speedButton().click();
            await settle();
            menu()!.dispatchEvent(new Event('pointerdown', { bubbles: true }));
            await settle();
            expect(menu()).not.toBeNull();
            document.body.dispatchEvent(new Event('pointerdown', { bubbles: true }));
            await settle();
            expect(menu()).toBeNull();

            speedButton().click();
            await settle();
            expect(player().handleKey(new KeyboardEvent('keydown', { key: 'Escape' }))).toBe(true);
            await settle();
            expect(menu()).toBeNull();
            expect(player().handleKey(new KeyboardEvent('keydown', { key: 'Escape' }))).toBe(false);

            speedButton().click();
            await settle();
            speedButton().click();
            await settle();
            expect(menu()).toBeNull();
            expect(video().playbackRate).toBe(1);
        });
    });

    describe('holding a finger on the right', () => {
        const surface = () => fixture.nativeElement.querySelector('.player-surface') as HTMLElement;
        const host = () => fixture.nativeElement.querySelector('sfe-video-player') as HTMLElement;

        function press(type: string, x: number, y = 100, pointerType = 'touch'): void {
            const event = new MouseEvent(type, { bubbles: true, cancelable: true, clientX: x, clientY: y });
            Object.defineProperty(event, 'pointerType', { value: pointerType });
            surface().dispatchEvent(event);
        }

        async function createPlaying(): Promise<void> {
            await create(false);
            surface().getBoundingClientRect = () => ({
                left: 0,
                top: 0,
                width: 1000,
                height: 500,
                right: 1000,
                bottom: 500,
                x: 0,
                y: 0,
                toJSON: () => ({}),
            });
            Object.defineProperty(video(), 'paused', { configurable: true, value: false });
            vi.useFakeTimers();
        }

        afterEach(() => vi.useRealTimers());

        it('plays at 2× after 1.5 s until the finger lifts, then at the chosen rate again', async () => {
            await createPlaying();
            press('pointerdown', 900);
            await vi.advanceTimersByTimeAsync(1400);
            expect(video().playbackRate).toBe(1);

            await vi.advanceTimersByTimeAsync(100);
            fixture.detectChanges();
            expect(video().playbackRate).toBe(2);
            expect(host().classList).toContain('fast');

            press('pointerup', 900);
            await vi.advanceTimersByTimeAsync(500);
            fixture.detectChanges();
            expect(video().playbackRate).toBe(1);
            expect(host().classList).not.toContain('fast');
            expect(host().classList).toContain('controls-visible'); // the lift was not taken for a tap
        });

        it('goes back to the rate of the speed button', async () => {
            await createPlaying();
            vi.useRealTimers();
            (fixture.nativeElement.querySelector('.player-speed') as HTMLButtonElement).click();
            await settle();
            (fixture.nativeElement.querySelectorAll('.player-speed-menu button')[1] as HTMLButtonElement).click();
            await settle();
            vi.useFakeTimers();

            press('pointerdown', 900);
            await vi.advanceTimersByTimeAsync(1500);
            expect(video().playbackRate).toBe(2);
            press('pointercancel', 900);
            expect(video().playbackRate).toBe(0.75);
        });

        it('does nothing on the left or middle, with a moving finger, a mouse or a paused video', async () => {
            await createPlaying();
            for (const x of [100, 500]) {
                press('pointerdown', x);
                await vi.advanceTimersByTimeAsync(2000);
                expect(video().playbackRate).toBe(1);
                press('pointerup', x);
            }

            press('pointerdown', 900);
            press('pointermove', 900, 150);
            await vi.advanceTimersByTimeAsync(2000);
            expect(video().playbackRate).toBe(1);
            press('pointerup', 900, 150);

            press('pointerdown', 900, 100, 'mouse');
            await vi.advanceTimersByTimeAsync(2000);
            expect(video().playbackRate).toBe(1);
            press('pointerup', 900, 100, 'mouse');

            Object.defineProperty(video(), 'paused', { configurable: true, value: true });
            press('pointerdown', 900);
            await vi.advanceTimersByTimeAsync(2000);
            expect(video().playbackRate).toBe(1);
        });
    });

    describe('taps on the picture', () => {
        const surface = () => fixture.nativeElement.querySelector('.player-surface') as HTMLElement;
        const host = () => fixture.nativeElement.querySelector('sfe-video-player') as HTMLElement;
        const hint = (side: string) => fixture.nativeElement.querySelector(`.player-hint.${side}`) as HTMLElement;

        function tap(x: number, pointerType = 'touch'): void {
            const event = new MouseEvent('pointerup', { bubbles: true, cancelable: true, clientX: x, clientY: 100 });
            Object.defineProperty(event, 'pointerType', { value: pointerType });
            surface().dispatchEvent(event);
        }

        async function createPlaying(): Promise<void> {
            await create(false);
            surface().getBoundingClientRect = () => ({ left: 0, width: 1000 }) as DOMRect;
            Object.defineProperty(video(), 'paused', { configurable: true, value: false });
            vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
        }

        afterEach(() => vi.useRealTimers());

        it('jumps on a double tap of a side, further with each tap that follows', async () => {
            await createPlaying();
            tap(900);
            tap(900);
            expect(hint('forward').textContent).toBe('+10 s');
            expect(hint('forward').classList).toContain('show');
            tap(900);
            expect(hint('forward').textContent).toBe('+20 s');

            tap(100);
            tap(100);
            expect(hint('back').textContent).toBe('−10 s');
            await vi.advanceTimersByTimeAsync(700);
            expect(hint('back').classList).not.toContain('show');
        });

        it('plays or pauses on a double tap of the middle, shows or hides the controls on a single one', async () => {
            await createPlaying();
            tap(500);
            tap(500);
            expect(HTMLMediaElement.prototype.pause).toHaveBeenCalledTimes(1);
            await vi.advanceTimersByTimeAsync(400);
            fixture.detectChanges();
            expect(host().classList).toContain('controls-visible');

            tap(500);
            await vi.advanceTimersByTimeAsync(400);
            fixture.detectChanges();
            expect(host().classList).not.toContain('controls-visible');

            tap(500, 'mouse');
            await vi.advanceTimersByTimeAsync(400);
            fixture.detectChanges();
            expect(host().classList).not.toContain('controls-visible');
        });
    });

    describe('conversion by the server', () => {
        @Component({
            imports: [VideoPlayerComponent],
            template: `
                <sfe-video-player
                    src="api/v1/files/raw/clip.avi"
                    [stream]="stream()"
                    [startAt]="startAt()"
                    (unsupported)="failures.push($event)"
                />
            `,
        })
        class StreamHost {
            readonly stream = signal<VideoStream | null>(null);
            readonly startAt = signal(0);
            readonly failures: boolean[] = [];
        }

        let host: ComponentFixture<StreamHost>;
        const element = () => host.nativeElement.querySelector('video') as HTMLVideoElement;
        const component = () => host.debugElement.children[0].componentInstance as VideoPlayerComponent;
        const convertButton = () => host.nativeElement.querySelector('.player-convert') as HTMLButtonElement | null;
        const timeText = () =>
            [...host.nativeElement.querySelectorAll('.player-time, .player-time-length')]
                .map((part) => (part as HTMLElement).textContent)
                .join(' ');

        function fakeStream(always = false, probe: StreamProbe | null = { duration: 600, transcoded: true }) {
            return {
                always,
                url: vi.fn((start: number) => `api/v1/streaming/play?t=${start}`),
                probe: vi.fn(() => Promise.resolve(probe)),
            };
        }

        /** jsdom's media elements neither seek nor know what they can seek in. */
        function fakeMedia(seekable: [number, number][] = []): void {
            let time = 0;
            Object.defineProperty(element(), 'currentTime', {
                configurable: true,
                get: () => time,
                set: (value: number) => (time = value),
            });
            Object.defineProperty(element(), 'seekable', {
                configurable: true,
                value: {
                    length: seekable.length,
                    start: (i: number) => seekable[i][0],
                    end: (i: number) => seekable[i][1],
                },
            });
        }

        async function createWith(stream: ReturnType<typeof fakeStream> | null, startAt = 0): Promise<void> {
            host = TestBed.createComponent(StreamHost);
            host.componentInstance.stream.set(stream);
            host.componentInstance.startAt.set(startAt);
            await settle();
        }

        it("says the browser can't play the video when the server converts none", async () => {
            await createWith(null);
            expect(convertButton()).toBeNull();
            element().dispatchEvent(new Event('error'));
            await settle();
            expect(host.componentInstance.failures).toEqual([false]);
        });

        it('plays the conversion from where it was to start when the file fails', async () => {
            const stream = fakeStream();
            await createWith(stream, 30);
            expect(element().getAttribute('src')).toBe('api/v1/files/raw/clip.avi');
            expect(convertButton()).not.toBeNull();

            element().dispatchEvent(new Event('error'));
            await settle();
            expect(stream.probe).toHaveBeenCalledOnce();
            expect(stream.url).toHaveBeenCalledWith(30);
            expect(element().getAttribute('src')).toBe('api/v1/streaming/play?t=30');
            expect(host.componentInstance.failures).toEqual([]);
            expect(convertButton()).toBeNull();

            fakeMedia();
            element().dispatchEvent(new Event('loadedmetadata'));
            await settle();
            expect(component().currentTime()).toBe(30);
            expect(timeText()).toBe('0:30 / 10:00'); // the length comes from the server

            element().dispatchEvent(new Event('error'));
            await settle();
            expect(host.componentInstance.failures).toEqual([true]);
        });

        it("converts a video whose pictures the browser can't decode", async () => {
            const stream = fakeStream();
            await createWith(stream);
            Object.defineProperty(element(), 'videoWidth', { configurable: true, value: 0 });
            element().dispatchEvent(new Event('loadedmetadata'));
            await settle();
            expect(element().getAttribute('src')).toBe('api/v1/streaming/play?t=0');
        });

        it("gives up when the server can't convert it either", async () => {
            await createWith(fakeStream(false, null));
            element().dispatchEvent(new Event('error'));
            await settle();
            expect(host.componentInstance.failures).toEqual([true]);
            expect(element().getAttribute('src')).toBe('api/v1/files/raw/clip.avi');
        });

        it('converts the video on screen with its button', async () => {
            const stream = fakeStream();
            await createWith(stream);
            convertButton()!.click();
            await settle();
            expect(element().getAttribute('src')).toBe('api/v1/streaming/play?t=0');
        });

        it('always converts, seeking within what arrived and asking again further away', async () => {
            const stream = fakeStream(true);
            await createWith(stream, 5);
            expect(element().getAttribute('src')).toBe('api/v1/streaming/play?t=5');
            expect(convertButton()).toBeNull();

            fakeMedia();
            expect(component().handleKey(new KeyboardEvent('keydown', { key: 'l' }))).toBe(true);
            await settle();
            expect(element().getAttribute('src')).toBe('api/v1/streaming/play?t=15');

            fakeMedia([[0, 60]]);
            component().handleKey(new KeyboardEvent('keydown', { key: 'l' }));
            await settle();
            expect(element().getAttribute('src')).toBe('api/v1/streaming/play?t=15');
            expect(element().currentTime).toBe(10);
            expect(component().currentTime()).toBe(25);
        });
    });

    describe('a narrow control row', () => {
        @Component({
            imports: [VideoPlayerComponent, ContextMenuComponent],
            template: `<sfe-video-player src="api/v1/files/raw?path=clip.webm" /><sfe-context-menu />`,
        })
        class NarrowHost {}

        let host: ComponentFixture<NarrowHost>;
        let rowWidth = 1000;
        const offsetWidth = Object.getOwnPropertyDescriptor(HTMLElement.prototype, 'offsetWidth')!;
        const clientWidth = Object.getOwnPropertyDescriptor(Element.prototype, 'clientWidth')!;
        const row = () => host.nativeElement.querySelector('.player-row') as HTMLElement;
        const more = () => row().querySelector('.overflow-more') as HTMLButtonElement;

        /** jsdom has no layout: every button and the position 40 px wide, the length 60, the row `rowWidth`. */
        function width(this: HTMLElement): number {
            if (this.classList.contains('player-row')) return rowWidth;
            return this.classList.contains('player-time-length') ? 60 : 40;
        }

        async function measure(px: number): Promise<void> {
            rowWidth = px;
            host.debugElement.query(By.directive(OverflowRowDirective)).injector.get(OverflowRowDirective).update();
            await Promise.resolve();
            await settle();
        }

        beforeEach(async () => {
            Object.defineProperty(HTMLElement.prototype, 'offsetWidth', { configurable: true, get: width });
            Object.defineProperty(Element.prototype, 'clientWidth', { configurable: true, get: width });
            (window as { ResizeObserver?: unknown }).ResizeObserver = class {
                observe(): void {
                    /* measured by update() */
                }
                unobserve(): void {
                    /* nothing observed */
                }
                disconnect(): void {
                    /* nothing observed */
                }
            };
            host = TestBed.createComponent(NarrowHost);
            await settle();
        });

        afterEach(() => {
            Object.defineProperty(HTMLElement.prototype, 'offsetWidth', offsetWidth);
            Object.defineProperty(Element.prototype, 'clientWidth', clientWidth);
            delete (window as { ResizeObserver?: unknown }).ResizeObserver;
        });

        it('keeps every control on one line when there is room, without "⋯"', async () => {
            await measure(1000);
            expect(row().querySelectorAll('[data-overflowed]').length).toBe(0);
            expect(more().classList).not.toContain('shown');
        });

        it('shortens the time first, with no "⋯" for it', async () => {
            // 9 × 40 + 60 = 420 (no gaps: no styles in the tests); without the length, 360 + the "⋯" 40 fit.
            await measure(410);
            expect([...row().querySelectorAll('[data-overflowed]')].map((item) => item.className)).toEqual([
                'player-time-length',
            ]);
            expect(more().classList).not.toContain('shown');
        });

        it('then moves the buttons into "⋯" from the right; play, mute and fullscreen stay', async () => {
            await measure(230);
            const gone = [...row().querySelectorAll<HTMLElement>(':scope > [data-overflowed]')];
            expect(gone.length).toBe(6); // back, forward, length, speed, loop, frame
            const stayed = [
                ...row().querySelectorAll<HTMLElement>(':scope > :not([data-overflowed]):not(.overflow-more)'),
            ];
            expect(stayed.map((item) => item.getAttribute('title') ?? item.className)).toEqual([
                'Play the video (K).',
                'player-time',
                'Turn the sound off (M).',
                'Show the video on the whole screen (F).',
            ]);
            expect(more().classList).toContain('shown');

            more().click();
            await settle();
            const entries = [...document.querySelectorAll<HTMLElement>('.item-menu-entry')];
            expect(entries.map((entry) => entry.dataset['entry'])).toEqual([
                'back',
                'forward',
                'speed',
                'loop',
                'saveFrame',
            ]);
            expect(document.querySelector('[data-entry="loop"]')?.getAttribute('aria-checked')).toBe('false');
            (document.querySelector('[data-entry="loop"]') as HTMLElement).click();
            await settle();
            expect((host.nativeElement.querySelector('video') as HTMLVideoElement).loop).toBe(true);
        });

        it('gives the speed as a submenu of rates in "⋯"', async () => {
            await measure(230);
            more().click();
            await settle();
            (document.querySelector('[data-entry="speed"]') as HTMLElement).click();
            await settle();
            const rates = [...document.querySelectorAll<HTMLElement>('.item-menu-entry')].map(
                (entry) => entry.dataset['entry'],
            );
            expect(rates).toEqual(['back', 'speed-0.5', 'speed-0.75', 'speed-1', 'speed-1.25', 'speed-1.5', 'speed-2']);
        });
    });

    describe('cinema mode and size', () => {
        @Component({
            imports: [VideoPlayerComponent],
            template: `<sfe-video-player src="api/v1/files/raw?path=clip.webm" [cinemaButton]="cinema()" />`,
        })
        class CinemaHost {
            readonly cinema = signal(true);
        }

        let host: ComponentFixture<CinemaHost>;
        const element = () => host.debugElement.children[0].nativeElement as HTMLElement;
        const component = () => host.debugElement.children[0].componentInstance as VideoPlayerComponent;
        const cinemaButton = () => host.nativeElement.querySelector('.player-cinema') as HTMLButtonElement | null;
        const minWidth = () => parseFloat(element().style.getPropertyValue('--player-min-width'));

        async function createWith(cinema: boolean): Promise<void> {
            host = TestBed.createComponent(CinemaHost);
            host.componentInstance.cinema.set(cinema);
            await settle();
        }

        it(
            'is at least as wide as the controls that stay (play, mute, fullscreen, "⋯", position), ' +
                'not wider with more buttons',
            async () => {
                await createWith(false);
                const without = minWidth();
                expect(without).toBeGreaterThanOrEqual(4 * 40 + 40);

                host.componentInstance.cinema.set(true);
                await settle();
                expect(cinemaButton()).not.toBeNull();
                expect(minWidth()).toBe(without); // the others go into the "⋯" menu when it is narrow
            },
        );

        it('switches cinema mode with its button and remembers it in this browser', async () => {
            await createWith(true);
            expect(element().classList).not.toContain('cinema');
            expect(cinemaButton()!.title).toBe('Spread the video over the whole width of the window (C).');

            cinemaButton()!.click();
            await settle();
            expect(element().classList).toContain('cinema');
            expect(cinemaButton()!.getAttribute('aria-pressed')).toBe('true');
            expect(cinemaButton()!.title).toBe('Bring the video back to its usual size (C).');
            expect(localStorage.getItem('sfe.player.cinema')).toBe('1');

            // The next video (the viewer makes a player per item) opens in cinema mode too.
            await createWith(true);
            expect(element().classList).toContain('cinema');
        });

        it('switches with the C key only where it is offered', async () => {
            await createWith(false);
            expect(cinemaButton()).toBeNull();
            expect(component().handleKey(new KeyboardEvent('keydown', { key: 'c' }))).toBe(false);
            expect(element().classList).not.toContain('cinema');

            await createWith(true);
            expect(component().handleKey(new KeyboardEvent('keydown', { key: 'C' }))).toBe(true);
            await settle();
            expect(element().classList).toContain('cinema');
        });
    });

    describe('fullscreen on a phone', () => {
        let lock: ReturnType<typeof vi.fn>;
        let unlock: ReturnType<typeof vi.fn>;
        let orientation: EventTarget & { type: string };
        let fullscreenElement: Element | null;

        const fullscreenButton = () =>
            fixture.nativeElement.querySelector('button[aria-label="Full screen"]') as HTMLButtonElement;
        const host = () => fixture.nativeElement.querySelector('sfe-video-player') as HTMLElement;

        async function goFullscreen(width: number, height: number): Promise<void> {
            await create(false);
            Object.defineProperty(video(), 'videoWidth', { configurable: true, value: width });
            Object.defineProperty(video(), 'videoHeight', { configurable: true, value: height });
            host().requestFullscreen = vi.fn(async () => {
                fullscreenElement = host();
                document.dispatchEvent(new Event('fullscreenchange'));
            });
            fullscreenButton().click();
            await settle();
        }

        beforeEach(() => {
            fullscreenElement = null;
            lock = vi.fn().mockResolvedValue(undefined);
            unlock = vi.fn();
            orientation = Object.assign(new EventTarget(), { type: 'portrait-primary', lock, unlock });
            Object.defineProperty(screen, 'orientation', { configurable: true, value: orientation });
            Object.defineProperty(document, 'fullscreenElement', { configurable: true, get: () => fullscreenElement });
            setMediaQuery('(pointer: coarse)', true);
        });

        afterEach(() => {
            setMediaQuery('(pointer: coarse)', false);
            delete (screen as { orientation?: unknown }).orientation;
            delete (document as { fullscreenElement?: unknown }).fullscreenElement;
        });

        it('turns the screen sideways for a wide video, and frees it on leaving', async () => {
            await goFullscreen(1920, 1080);
            expect(lock).toHaveBeenCalledWith('landscape');

            fullscreenElement = null;
            document.dispatchEvent(new Event('fullscreenchange'));
            expect(unlock).toHaveBeenCalledTimes(1);
        });

        it(
            'holds the screen sideways when it turns back while in fullscreen (a seek reloading the ' + 'video)',
            async () => {
                await goFullscreen(1920, 1080);
                lock.mockClear();

                // Chrome let it go: upright again.
                orientation.type = 'portrait-primary';
                orientation.dispatchEvent(new Event('change'));
                expect(lock).toHaveBeenCalledWith('landscape');

                // A conversion asked from elsewhere loads again.
                lock.mockClear();
                video().dispatchEvent(new Event('loadedmetadata'));
                expect(lock).toHaveBeenCalledWith('landscape');

                // Sideways turns are left alone; after fullscreen nothing is held any more.
                lock.mockClear();
                orientation.type = 'landscape-secondary';
                orientation.dispatchEvent(new Event('change'));
                fullscreenElement = null;
                document.dispatchEvent(new Event('fullscreenchange'));
                orientation.type = 'portrait-primary';
                orientation.dispatchEvent(new Event('change'));
                video().dispatchEvent(new Event('loadedmetadata'));
                expect(lock).not.toHaveBeenCalled();
            },
        );

        it('leaves a tall video as it is', async () => {
            await goFullscreen(1080, 1920);
            expect(host().requestFullscreen).toHaveBeenCalled();
            expect(lock).not.toHaveBeenCalled();

            fullscreenElement = null;
            document.dispatchEvent(new Event('fullscreenchange'));
            expect(unlock).not.toHaveBeenCalled();
        });

        it('leaves the screen alone with a mouse', async () => {
            setMediaQuery('(pointer: coarse)', false);
            await goFullscreen(1920, 1080);
            expect(lock).not.toHaveBeenCalled();
        });

        it('frees the screen when the player closes in fullscreen', async () => {
            document.exitFullscreen = vi.fn().mockResolvedValue(undefined);
            await goFullscreen(1920, 1080);

            fixture.destroy();

            expect(unlock).toHaveBeenCalledTimes(1);
            delete (document as Partial<Document>).exitFullscreen;
        });
    });

    it('toggles the loop with the R key', async () => {
        await create(true);
        expect(player().handleKey(new KeyboardEvent('keydown', { key: 'R' }))).toBe(true);
        await settle();
        expect(video().loop).toBe(false);

        expect(player().handleKey(new KeyboardEvent('keydown', { key: 'r', ctrlKey: true }))).toBe(false);
        await settle();
        expect(video().loop).toBe(false);
    });

    describe('Save this frame', () => {
        function decoded(): void {
            Object.defineProperty(video(), 'videoWidth', { value: 1920 });
            Object.defineProperty(video(), 'videoHeight', { value: 1080 });
            Object.defineProperty(video(), 'readyState', { value: 4 });
        }

        it('downloads the frame as a PNG when the browser lets canvases be read back', async () => {
            fakeCanvases();
            vi.stubGlobal(
                'URL',
                Object.assign(class extends URL {}, { createObjectURL: () => 'blob:frame', revokeObjectURL: () => {} }),
            );
            vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});
            await create(false);
            decoded();

            expect(player().handleKey(new KeyboardEvent('keydown', { key: 's' }))).toBe(true);

            expect(HTMLCanvasElement.prototype.toBlob).toHaveBeenCalledWith(expect.any(Function), 'image/png');
            expect(TestBed.inject(ToastService).toasts()).toEqual([]);
        });

        it('says why and saves nothing when the browser refuses (Firefox resistFingerprinting)', async () => {
            fakeCanvases({ readable: false });
            await create(false);
            decoded();

            player().handleKey(new KeyboardEvent('keydown', { key: 's' }));

            expect(HTMLCanvasElement.prototype.toBlob).not.toHaveBeenCalled();
            const toast = TestBed.inject(ToastService).toasts().at(-1)!;
            expect(toast.level).toBe('error');
            expect(toast.message).toContain('privacy.resistFingerprinting');
        });
    });
});
