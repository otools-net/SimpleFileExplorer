import { ComponentFixture, TestBed } from '@angular/core/testing';
import { item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ContextMenu, ContextMenuComponent } from '../../menus/context-menu';
import { Dialogs } from '../dialogs.service';
import { FolderMenu } from '../folder-menu';
import { ListingStore } from '../listing.store';
import { ViewerComponent } from './viewer.component';

describe('ViewerComponent › Slideshow', () => {
    let fixture: ComponentFixture<ViewerComponent>;
    let element: HTMLElement;
    let store: ListingStore;

    const notes = item('Photos/notes.txt', { kind: 'file' });
    const one = item('Photos/one.jpg', { kind: 'image' });
    const song = item('Photos/song.mp3', { kind: 'audio' });
    const two = item('Photos/two.jpg', { kind: 'image' });
    const clip = item('Photos/clip.mp4', { kind: 'video' });
    const dialog = () => element.querySelector('dialog')!;
    const title = () => element.querySelector('.viewer-title strong')!.textContent;
    const bar = () => element.querySelector('sfe-slideshow');
    const button = (label: string) => element.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!;

    async function key(name: string): Promise<KeyboardEvent> {
        const event = new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true });
        dialog().dispatchEvent(event);
        await settle();
        return event;
    }

    /** A key pressed while the timers are fake (`settle` would wait forever). */
    async function keyNow(name: string): Promise<void> {
        dialog().dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true }));
        await wait(0);
    }

    /** Waits (with fake timers) for `seconds`, and draws what changed. */
    async function wait(seconds: number): Promise<void> {
        await vi.advanceTimersByTimeAsync(seconds * 1000);
        fixture.detectChanges();
        await vi.advanceTimersByTimeAsync(0);
    }

    beforeEach(async () => {
        vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
        vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
        vi.spyOn(HTMLMediaElement.prototype, 'load').mockImplementation(() => {});
        const api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
        store = TestBed.inject(ListingStore);
        store.items.set([notes, one, song, two, clip]);
        TestBed.createComponent(ContextMenuComponent);
        fixture = TestBed.createComponent(ViewerComponent);
        element = fixture.nativeElement;
        await fixture.whenStable();
    });

    afterEach(() => {
        vi.useRealTimers();
        TestBed.resetTestingModule();
        vi.restoreAllMocks();
        localStorage.clear();
    });

    it('starts with P at the picture shown, shows its bar, and stops with Esc, the viewer staying open', async () => {
        fixture.componentInstance.open(one);
        await settle();

        expect((await key('p')).defaultPrevented).toBe(true);
        await vi.waitFor(() => expect(bar()).toBeTruthy());
        expect(title()).toBe('one.jpg');

        expect((await key('Escape')).defaultPrevented).toBe(true);
        expect(bar()).toBeNull();
        expect(dialog().open).toBe(true);
    });

    it('steps to the next picture after the interval, and Space pauses it', async () => {
        fixture.componentInstance.open(one);
        await settle();
        await key('p');
        await vi.waitFor(() => expect(bar()).toBeTruthy());
        vi.useFakeTimers();
        // The bar came after the slideshow started: its interval starts now.
        await keyNow(' ');
        await keyNow(' ');

        await wait(5);
        expect(title()).toBe('two.jpg');

        await keyNow(' ');
        await wait(30);
        expect(title()).toBe('two.jpg');
        expect(button('Play')).toBeTruthy();
    });

    it('pauses with Space even when a button of the viewer has the focus', async () => {
        fixture.componentInstance.open(one);
        await settle();
        await key('p');
        await vi.waitFor(() => expect(bar()).toBeTruthy());

        const space = new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true });
        button('Tags').dispatchEvent(space);
        await settle();

        expect(space.defaultPrevented).toBe(true);
        expect(button('Play')).toBeTruthy();
    });

    it('pauses on a tap on the picture instead of zooming it', async () => {
        fixture.componentInstance.open(one);
        await settle();
        await key('p');
        await vi.waitFor(() => expect(bar()).toBeTruthy());

        element.querySelector('.viewer-stage > img')!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
        await settle();

        expect(button('Play')).toBeTruthy();
        expect(element.querySelector('.viewer-stage')!.classList).not.toContain('zoomed');
    });

    it('starts at the next picture when the file shown is not one, past videos while they are off', async () => {
        fixture.componentInstance.open(notes, { asText: true });
        await settle();

        await fixture.componentInstance.slideshow.start();
        await settle();

        expect(title()).toBe('one.jpg');
        expect(fixture.componentInstance.slideshow.on()).toBe(true);
    });

    it('plays a video to its end when videos are on, then goes on', async () => {
        localStorage.setItem('sfe.slideshow.videos', '1');
        fixture.componentInstance.open(clip);
        await settle();
        await key('p');
        await vi.waitFor(() => expect(bar()).toBeTruthy());

        element.querySelector('video')!.dispatchEvent(new Event('ended'));
        await settle();

        // After the last file, the first picture of the listing again.
        await vi.waitFor(() => expect(title()).toBe('one.jpg'));
    });

    it('is in the menu of the file shown, which stops it while it plays', async () => {
        fixture.componentInstance.open(one);
        await settle();
        const menu = TestBed.inject(ContextMenu);
        button('More actions').click();
        await settle();
        const start = document.querySelector<HTMLElement>('.item-menu [data-entry="slideshow"]')!;
        expect(start.textContent).toContain('Slideshow');

        start.click();
        await vi.waitFor(() => expect(bar()).toBeTruthy());
        menu.close();
        button('More actions').click();
        await settle();
        document.querySelector<HTMLElement>('.item-menu [data-entry="slideshow"]')!.click();
        await settle();

        expect(bar()).toBeNull();
    });

    it("starts from the folder's menu at the first picture of the listing, the viewer closed", async () => {
        TestBed.inject(Dialogs).viewer.set(fixture.componentInstance);
        store.status.set('ready');
        const entry = TestBed.inject(FolderMenu)
            .entries()
            .find((each) => each.id === 'slideshow')!;

        entry.run!();
        await vi.waitFor(() => expect(bar()).toBeTruthy());

        expect(dialog().open).toBe(true);
        expect(title()).toBe('one.jpg');
    });

    it("offers no slideshow in the folder's menu without a picture loaded", () => {
        TestBed.inject(Dialogs).viewer.set(fixture.componentInstance);
        store.status.set('ready');
        store.items.set([notes, song]);

        expect(
            TestBed.inject(FolderMenu)
                .entries()
                .map((each) => each.id),
        ).not.toContain('slideshow');
    });

    it('stops when the viewer closes', async () => {
        fixture.componentInstance.open(one);
        await settle();
        await key('p');
        await vi.waitFor(() => expect(bar()).toBeTruthy());

        fixture.componentInstance.close();
        await settle();

        expect(fixture.componentInstance.slideshow.on()).toBe(false);
    });
});
