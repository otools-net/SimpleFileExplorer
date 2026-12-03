import { ComponentFixture, TestBed } from '@angular/core/testing';
import { item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ToastService } from '../../core/feedback/toast.service';
import { ListingStore } from '../listing.store';
import { ViewerComponent } from './viewer.component';

describe('ViewerComponent › Following the file shown', () => {
    let fixture: ComponentFixture<ViewerComponent>;
    let element: HTMLElement;
    let store: ListingStore;
    let toast: ReturnType<typeof vi.spyOn>;

    const first = item('Media/first.jpg', { kind: 'image' });
    const second = item('Media/second.jpg', { kind: 'image' });
    const notes = item('Media/notes.dat', { kind: 'file' });
    const third = item('Media/third.jpg', { kind: 'image' });
    const dialog = () => element.querySelector('dialog')!;
    const title = () => element.querySelector('.viewer-title strong')!.textContent;

    async function open(shown: typeof first): Promise<void> {
        fixture.componentInstance.open(shown);
        await settle();
    }

    beforeEach(async () => {
        const api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
        store = TestBed.inject(ListingStore);
        store.items.set([first, second, notes, third]);
        toast = vi.spyOn(TestBed.inject(ToastService), 'show');
        fixture = TestBed.createComponent(ViewerComponent);
        element = fixture.nativeElement;
        await fixture.whenStable();
    });

    afterEach(() => {
        TestBed.resetTestingModule();
        vi.restoreAllMocks();
    });

    it('shows the file under its new name when this tab renames it', async () => {
        await open(second);

        store.applyRenamed(second.path, item('Media/renamed.jpg', { kind: 'image' }));
        await settle();

        expect(dialog().open).toBe(true);
        expect(title()).toBe('renamed.jpg');
        expect(element.querySelector('.viewer-stage img')!.getAttribute('src')).toContain('renamed.jpg');
        expect(toast).not.toHaveBeenCalled();
    });

    it('shows the next file in place of one deleted here, without a toast', async () => {
        await open(second);

        store.applyRemoved([second.path]);
        await settle();

        expect(title()).toBe('third.jpg');
        expect(toast).not.toHaveBeenCalled();
    });

    it('shows the one before when the last file goes, and closes when none is left', async () => {
        await open(third);

        store.applyRemoved([third.path]);
        await settle();
        expect(title()).toBe('second.jpg');

        store.applyRemoved([first.path, second.path]);
        await settle();
        expect(dialog().open).toBe(false);
    });

    it('skips several files deleted together', async () => {
        await open(first);

        store.applyRemoved([first.path, second.path]);
        await settle();

        expect(title()).toBe('third.jpg');
    });

    it('says so when the file left the folder elsewhere (a refresh of the listing)', async () => {
        await open(second);

        store.items.set([first, notes, third]);
        await settle();

        expect(title()).toBe('third.jpg');
        expect(toast).toHaveBeenCalledWith(expect.stringContaining('second.jpg'));
    });

    it('stays when another file is renamed or deleted, and ignores edits made before it opened', async () => {
        store.applyRenamed(first.path, item('Media/first-old.jpg', { kind: 'image' }));
        store.items.set([first, second, notes, third]);
        await open(first);

        store.applyRemoved([third.path]);
        await settle();

        expect(title()).toBe('first.jpg');
        expect(dialog().open).toBe(true);
    });

    it('lets another listing replace the file shown without stepping', async () => {
        await open(second);

        store.generation.update((value) => value + 1);
        store.items.set([third]);
        await settle();

        expect(title()).toBe('second.jpg');
        expect(toast).not.toHaveBeenCalled();
    });
});
