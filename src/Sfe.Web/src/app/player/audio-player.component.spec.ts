import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle } from '../../testing/fakes';
import { ContextMenu, ContextMenuComponent } from '../menus/context-menu';
import { LibraryItem } from '../core/models/models';
import { AudioPlayerComponent } from './audio-player.component';

describe('AudioPlayerComponent', () => {
    @Component({
        imports: [AudioPlayerComponent],
        template: `<sfe-audio-player
            src="api/v1/files/raw?path=song.mp3"
            name="song.mp3"
            [seekStep]="10"
            [loop]="loop()"
            [listed]="listed()"
            [playbackOf]="item()"
            (finished)="finished = finished + 1"
            (unsupported)="unsupported = true"
        />`,
    })
    class Host {
        readonly loop = signal(false);
        readonly listed = signal(false);
        readonly item = signal<LibraryItem | null>(null);
        finished = 0;
        unsupported = false;
    }

    let fixture: ComponentFixture<Host>;
    let play: ReturnType<typeof vi.spyOn>;
    let pause: ReturnType<typeof vi.spyOn>;

    const element = () => fixture.nativeElement as HTMLElement;
    const audio = () => element().querySelector('audio') as HTMLAudioElement;
    const player = () => fixture.debugElement.children[0].componentInstance as AudioPlayerComponent;
    const button = (label: string) => element().querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!;

    /** The audio element as a browser would have it: its length known, playing or paused. */
    function media(changes: { duration?: number; paused?: boolean; currentTime?: number }): void {
        if (changes.duration !== undefined)
            Object.defineProperty(audio(), 'duration', { value: changes.duration, configurable: true });
        if (changes.paused !== undefined)
            Object.defineProperty(audio(), 'paused', { value: changes.paused, configurable: true });
        if (changes.currentTime !== undefined) audio().currentTime = changes.currentTime;
    }

    function key(name: string): boolean {
        return player().handleKey(new KeyboardEvent('keydown', { key: name }));
    }

    async function create(loop = false, listed = false): Promise<void> {
        TestBed.createComponent(ContextMenuComponent);
        fixture = TestBed.createComponent(Host);
        fixture.componentInstance.loop.set(loop);
        fixture.componentInstance.listed.set(listed);
        await settle();
    }

    beforeEach(() => {
        // jsdom doesn't play media.
        play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
        pause = vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
        vi.spyOn(HTMLMediaElement.prototype, 'load').mockImplementation(() => {});
    });

    afterEach(() => {
        TestBed.resetTestingModule(); // destroys the players while the media methods are still stubbed
        vi.restoreAllMocks();
        localStorage.clear();
    });

    it('plays the file at once, with its name, and pauses and plays with its button and K', async () => {
        await create();

        expect(audio().getAttribute('src')).toBe('api/v1/files/raw?path=song.mp3');
        expect(element().querySelector('.audio-name')!.textContent).toBe('song.mp3');
        expect(element().querySelector('.audio-byline')).toBeNull();
        expect(play).toHaveBeenCalledTimes(1);

        media({ paused: false });
        audio().dispatchEvent(new Event('play'));
        await settle();
        expect(button('Pause').title).toBe('Pause the audio file (K).');
        button('Pause').click();
        expect(pause).toHaveBeenCalled();

        media({ paused: true });
        expect(key('k')).toBe(true);
        expect(play).toHaveBeenCalledTimes(2);
    });

    it("shows the title, the artist and the album that the file's tags give", async () => {
        TestBed.createComponent(ContextMenuComponent);
        fixture = TestBed.createComponent(Host);
        const tags = { title: 'Morning Light', artist: null, albumArtist: 'Various', album: 'Test Pressings' };
        fixture.componentInstance.item.set({
            name: 'song.mp3',
            path: 'song.mp3',
            kind: 'audio',
            extension: 'mp3',
            size: 1,
            modified: null,
            music: { ...tags, track: 3, disc: null, year: 2004, genre: 'Rock' },
        });
        await settle();

        const name = element().querySelector<HTMLElement>('.audio-name')!;
        expect(name.textContent).toBe('Morning Light');
        expect(name.title).toBe('song.mp3');
        expect(element().querySelector('.audio-byline')!.textContent).toBe('Various — Test Pressings');
    });

    it('shows the position and the length, and jumps by the step with its buttons and J / L', async () => {
        await create();
        media({ duration: 95, currentTime: 30 });
        audio().dispatchEvent(new Event('timeupdate'));
        await settle();

        expect(element().querySelector('.audio-times')!.textContent).toBe('0:301:35');
        button('Forward 10 seconds').click();
        expect(audio().currentTime).toBe(40);
        expect(key('j')).toBe(true);
        expect(audio().currentTime).toBe(30);
        // Never past the end, nor before the start.
        media({ currentTime: 90 });
        key('l');
        expect(audio().currentTime).toBe(95);
        media({ currentTime: 4 });
        key('j');
        expect(audio().currentTime).toBe(0);
    });

    it('loops when asked, and only then says it finished at the end', async () => {
        await create(true);
        expect(audio().loop).toBe(true);
        audio().dispatchEvent(new Event('ended'));
        expect(fixture.componentInstance.finished).toBe(0);

        key('r');
        await settle();
        expect(audio().loop).toBe(false);
        audio().dispatchEvent(new Event('ended'));
        expect(fixture.componentInstance.finished).toBe(1);
    });

    it('mutes with M, sets the volume with its slider, and leaves F, S and C to the page', async () => {
        await create();

        expect(key('m')).toBe(true);
        expect(audio().muted).toBe(true);
        const volume = element().querySelector<HTMLInputElement>('.audio-volume')!;
        volume.value = '0.4';
        volume.dispatchEvent(new Event('input'));
        expect(audio().volume).toBeCloseTo(0.4);
        expect(audio().muted).toBe(false);
        expect(['f', 's', 'c'].map(key)).toEqual([false, false, false]);
    });

    it('lists the rates in the menu from its speed button, and plays at the one picked', async () => {
        await create();
        const menu = TestBed.inject(ContextMenu);

        element().querySelector<HTMLButtonElement>('.player-speed')!.click();
        await settle();
        const rates = menu.open()!.target.entries();
        expect(rates.map((entry) => entry.label)).toEqual(['0.5×', '0.75×', '1×', '1.25×', '1.5×', '2×']);
        expect(rates[0].title).toBe('Play the audio file at 0.5× its normal speed.');

        rates[4].run!();
        await settle();
        expect(audio().playbackRate).toBe(1.5);
        expect(element().querySelector('.player-speed')!.textContent).toBe('1.5×');
    });

    it("has its controls in a right-click menu, and says when the file can't be played", async () => {
        await create();

        expect(
            player()
                .menuEntries()
                .map((entry) => entry.id),
        ).toEqual(['play', 'speed', 'loop', 'mute']);
        audio().dispatchEvent(new Event('error'));
        expect(fixture.componentInstance.unsupported).toBe(true);
    });

    it('offers Play next in the viewer only, on by default and remembered by the browser', async () => {
        await create();
        expect(element().querySelector('.audio-play-next')).toBeNull();
        expect(player().playsNext()).toBe(false);

        TestBed.resetTestingModule();
        await create(false, true);
        const next = () => element().querySelector<HTMLButtonElement>('.audio-play-next')!;
        expect(next().getAttribute('aria-pressed')).toBe('true');
        expect(next().title).toBe('Stop playing the next audio file of the listing when this one ends.');
        expect(player().playsNext()).toBe(true);

        next().click();
        await settle();
        expect(player().playsNext()).toBe(false);
        expect(next().title).toBe('Play the next audio file of the listing when this one ends.');

        TestBed.resetTestingModule();
        await create(false, true);
        expect(next().getAttribute('aria-pressed')).toBe('false');
    });

    it('never plays the next file while looping', async () => {
        await create(true, true);

        expect(player().playsNext()).toBe(false);
    });
});
