import { ComponentFixture, TestBed } from '@angular/core/testing';
import { item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ContextMenu, ContextMenuComponent } from '../../menus/context-menu';
import { ListingStore } from '../listing.store';
import { ViewerComponent } from './viewer.component';

describe('ViewerComponent › Audio', () => {
    let fixture: ComponentFixture<ViewerComponent>;
    let element: HTMLElement;
    let play: ReturnType<typeof vi.spyOn>;

    const song = item('Music/song.mp3', { kind: 'audio' });
    const cover = item('Music/cover.jpg', { kind: 'image' });
    const tune = item('Music/tune.wav', { kind: 'audio' });
    const title = () => element.querySelector('.viewer-title strong')!.textContent;
    const audio = () => element.querySelector<HTMLAudioElement>('sfe-audio-player audio')!;

    beforeEach(async () => {
        play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
        vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
        vi.spyOn(HTMLMediaElement.prototype, 'load').mockImplementation(() => {});
        const api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
        TestBed.inject(ListingStore).items.set([song, cover, tune]);
        TestBed.createComponent(ContextMenuComponent);
        fixture = TestBed.createComponent(ViewerComponent);
        element = fixture.nativeElement;
        await fixture.whenStable();
        fixture.componentInstance.open(song);
        await settle();
    });

    afterEach(() => {
        TestBed.resetTestingModule();
        vi.restoreAllMocks();
        localStorage.clear();
    });

    it("plays an audio file in SFE's player, whose keys work in the viewer", async () => {
        expect(element.querySelector('.viewer-stage sfe-audio-player audio')!.getAttribute('src')).toContain(
            'song.mp3',
        );
        const calls = play.mock.calls.length;

        const k = new KeyboardEvent('keydown', { key: 'k', bubbles: true, cancelable: true });
        element.querySelector('dialog')!.dispatchEvent(k);

        expect(k.defaultPrevented).toBe(true);
        expect(play.mock.calls.length).toBe(calls + 1);
    });

    it("opens the viewer's menu on a right click, the player's entries first", async () => {
        element
            .querySelector('.viewer-stage')!
            .dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 5, clientY: 5 }));
        await settle();

        const ids = TestBed.inject(ContextMenu)
            .open()!
            .target.entries()
            .map((entry) => entry.id);
        expect(ids.slice(0, 4)).toEqual(['play', 'speed', 'loop', 'mute']);
        expect(ids).toEqual(expect.arrayContaining(['rename', 'delete', 'properties']));
    });

    it('plays the next audio file of the listing at the end, past the files that are not audio', async () => {
        audio().dispatchEvent(new Event('ended'));
        await settle();

        expect(title()).toBe('tune.wav');
        expect(audio().getAttribute('src')).toContain('tune.wav');
        // The last one: nothing after it, it stays.
        audio().dispatchEvent(new Event('ended'));
        await settle();
        expect(title()).toBe('tune.wav');
    });

    it('stays at the end when Play next is off', async () => {
        element.querySelector<HTMLButtonElement>('.audio-play-next')!.click();
        await settle();

        audio().dispatchEvent(new Event('ended'));
        await settle();

        expect(title()).toBe('song.mp3');
    });
});
