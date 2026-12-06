import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ToastService } from '../../core/feedback/toast.service';
import { LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { ItemCommands } from '../../files/commands/item-commands';
import {
    ALL_RIGHTS,
    ApiMock,
    item,
    limitedConfig,
    loadConfig,
    mockApi,
    settle,
    testProviders,
} from '../../../testing/fakes';
import { PlaybackMarkComponent } from './playback-mark.component';
import { PlaybackMarks } from './playback-marks.service';

@Component({
    selector: 'sfe-playback-host',
    imports: [PlaybackMarkComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `<sfe-playback-mark [item]="file()" />`,
})
class HostComponent {
    readonly file = signal<LibraryItem>(item('Media/clip.mp4'));
}

describe('Watched files and how far they were played', () => {
    let api: ApiMock;
    let marks: PlaybackMarks;
    let toasts: ToastService;
    const started = item('Media/started.mp4', {
        duration: 600,
        playback: { position: 150, duration: 600, finished: false },
    });
    const watched = item('Media/watched.mkv', { playback: { position: 0, duration: null, finished: true } });
    const fresh = item('Media/fresh.mp4');
    const photo = item('Media/photo.jpg');

    async function setUp(rights: string[] = ALL_RIGHTS): Promise<void> {
        await loadConfig(api, limitedConfig(rights));
        marks = TestBed.inject(PlaybackMarks);
    }

    beforeEach(() => {
        api = mockApi();
        api.setWatched.mockImplementation(async (change) =>
            change.paths.map((path) => ({ path, position: 0, duration: null, finished: change.watched })),
        );
        TestBed.configureTestingModule({ providers: testProviders(api) });
        toasts = TestBed.inject(ToastService);
        vi.spyOn(toasts, 'success').mockImplementation(() => {});
        vi.spyOn(toasts, 'error').mockImplementation(() => {});
    });

    afterEach(() => vi.restoreAllMocks());

    it('reads what the listing gave, then what this tab learnt', async () => {
        await setUp();

        expect(marks.progress(started)).toBe(0.25);
        expect(marks.watched(watched)).toBe(true);
        expect(marks.progress(fresh)).toBeNull();

        marks.show([{ path: fresh.path, position: 30, duration: 120, finished: false }]);
        marks.show([{ path: started.path, position: 590, duration: 600, finished: true }]);

        expect(marks.progress(fresh)).toBe(0.25);
        expect(marks.watched(started)).toBe(true);
        expect(marks.progress(started)).toBeNull();
    });

    it('follows only video and audio files, with the right', async () => {
        await setUp();
        expect(marks.canTrack(fresh)).toBe(true);
        expect(marks.canTrack(item('Music/song.mp3', { kind: 'audio' }))).toBe(true);
        expect(marks.canTrack(photo)).toBe(false);
        expect(marks.canTrack(item('Books/guide.pdf', { kind: 'file' }))).toBe(true);
        expect(marks.canTrack(item('Books/novel.epub', { kind: 'file' }))).toBe(true);
        expect(marks.canTrack(item('Books/notes.txt', { kind: 'file' }))).toBe(false);

        await setUp(ALL_RIGHTS.filter((right) => right !== Rights.playback));
        expect(marks.canTrack(fresh)).toBe(false);
    });

    it('marks files as watched and unwatched, and says how many', async () => {
        await setUp();

        await marks.setWatched([started, fresh, photo], true);
        expect(api.setWatched).toHaveBeenCalledWith({ paths: [started.path, fresh.path], watched: true });
        expect(marks.watched(fresh)).toBe(true);
        expect(toasts.success).toHaveBeenCalledWith('2 files marked as watched.');

        await marks.setWatched([watched], false);
        expect(marks.state(watched)).toBeNull();
    });

    it('says "read" for documents: in the menu, the toast and on the tile', async () => {
        await setUp();
        const guide = item('Books/guide.pdf', {
            kind: 'file',
            playback: { position: 3, duration: 12, finished: false },
        });
        const commands = TestBed.inject(ItemCommands);

        expect(commands.entry('watched', { item: guide, targets: [guide] })?.label).toBe('Mark as read');
        expect(commands.entry('watched', { item: guide, targets: [guide, fresh] })?.label).toBe('Mark as watched');
        expect(marks.progress(guide)).toBe(0.25);
        const fixture = TestBed.createComponent(HostComponent);
        fixture.componentInstance.file.set(guide);
        fixture.detectChanges();
        expect((fixture.nativeElement as HTMLElement).querySelector('.playback-bar')?.getAttribute('title')).toBe(
            'You have read 25 % of this document.',
        );

        await marks.setWatched([guide], true);
        expect(toasts.success).toHaveBeenCalledWith('1 document marked as read.');
        expect(commands.entry('watched', { item: guide, targets: [guide] })?.label).toBe('Mark as unread');
    });

    it('goes back as it was when the server refuses', async () => {
        await setUp();
        api.setWatched.mockRejectedValue(new Error('No room'));

        await marks.setWatched([started], true);

        expect(marks.watched(started)).toBe(false);
        expect(marks.progress(started)).toBe(0.25);
        expect(toasts.error).toHaveBeenCalledWith('Could not save what you watched: No room');
    });

    it('offers Mark as watched, then Mark as unwatched, in the item menu', async () => {
        await setUp();
        const commands = TestBed.inject(ItemCommands);
        const entry = (target: LibraryItem) => commands.entry('watched', { item: target, targets: [target] });

        expect(entry(fresh)?.label).toBe('Mark as watched');
        expect(entry(watched)?.label).toBe('Mark as unwatched');
        expect(entry(photo)).toBeNull();
        expect(commands.entry('watched', { item: watched, targets: [watched, fresh] })?.label).toBe('Mark as watched');

        entry(fresh)!.run();
        await settle();
        expect(api.setWatched).toHaveBeenCalledWith({ paths: [fresh.path], watched: true });
    });

    it('shows a bar on a file started and a tick on a file watched', async () => {
        await setUp();
        const fixture = TestBed.createComponent(HostComponent);
        const element = fixture.nativeElement as HTMLElement;
        const shown = (file: LibraryItem) => {
            fixture.componentInstance.file.set(file);
            fixture.detectChanges();
        };

        shown(started);
        const bar = element.querySelector<HTMLElement>('.playback-bar > span');
        expect(bar?.style.width).toBe('25%');
        expect(element.querySelector('.playback-bar')?.getAttribute('aria-label')).toBe(
            'You played 25 % of this file.',
        );

        shown(watched);
        expect(element.querySelector('.watched-mark')?.getAttribute('title')).toBe('You have watched this file.');

        shown(fresh);
        expect(element.querySelector<HTMLElement>('sfe-playback-mark')?.hidden).toBe(true);
    });
});
