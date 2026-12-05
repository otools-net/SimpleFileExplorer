import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ConfigService } from '../../core/config.service';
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
import { FileMarks } from './file-marks.service';
import { FavouriteButtonComponent } from './favourite-button.component';
import { ViewerMarksComponent } from './viewer-marks.component';

/** A server answering each change as it was asked. */
function fakeServer(api: ApiMock): void {
    api.setFavourites.mockImplementation(async (change) =>
        change.paths.map((path) => ({ path, favourite: change.favourite })),
    );
    api.rateFiles.mockImplementation(async (change) =>
        change.paths.map((path) => ({ path, rating: change.rating || null })),
    );
}

function key(name: string, options: KeyboardEventInit = {}): KeyboardEvent {
    return new KeyboardEvent('keydown', { key: name, ...options });
}

@Component({
    selector: 'sfe-marks-host',
    imports: [FavouriteButtonComponent, ViewerMarksComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `<button [sfeFavourite]="file()"></button><sfe-viewer-marks [item]="file()" />`,
})
class HostComponent {
    readonly file = signal<LibraryItem>(item('Media/photo.jpg'));
}

describe('Favourites and ratings', () => {
    let api: ApiMock;
    let marks: FileMarks;
    let toasts: ToastService;
    const photo = item('Media/photo.jpg');
    const clip = item('Media/clip.mp4', { favourite: true, rating: 4 });

    async function setUp(rights: string[] = ALL_RIGHTS): Promise<void> {
        await loadConfig(api, limitedConfig(rights));
        marks = TestBed.inject(FileMarks);
    }

    beforeEach(() => {
        api = mockApi();
        fakeServer(api);
        TestBed.configureTestingModule({ providers: testProviders(api) });
        toasts = TestBed.inject(ToastService);
        vi.spyOn(toasts, 'success').mockImplementation(() => {});
        vi.spyOn(toasts, 'error').mockImplementation(() => {});
    });

    afterEach(() => vi.restoreAllMocks());

    it('reads the favourites and ratings the listing gave, then the ones changed in this tab', async () => {
        await setUp();

        expect(marks.isFavourite(photo)).toBe(false);
        expect(marks.isFavourite(clip)).toBe(true);
        expect(marks.stars(clip)).toBe(4);

        await marks.toggleFavourite(photo);
        await marks.rate(clip, 2);

        expect(api.setFavourites).toHaveBeenCalledWith({ paths: ['Media/photo.jpg'], favourite: true });
        expect(api.rateFiles).toHaveBeenCalledWith({ paths: ['Media/clip.mp4'], rating: 2 });
        expect(marks.isFavourite(photo)).toBe(true);
        expect(marks.stars(clip)).toBe(2);
        expect(marks.isFavourite(clip)).toBe(true);
    });

    it('takes the rating away when the stars it has are given again', async () => {
        await setUp();

        await marks.rate(clip, 4);

        expect(api.rateFiles).toHaveBeenCalledWith({ paths: ['Media/clip.mp4'], rating: 0 });
        expect(marks.stars(clip)).toBe(0);
    });

    it('shows a change at once and puts it back when the server refuses it', async () => {
        await setUp();
        let refuse!: (error: Error) => void;
        api.setFavourites.mockReturnValue(new Promise((_, reject) => (refuse = reject)));

        const saving = marks.toggleFavourite(photo);
        const shownAtOnce = marks.isFavourite(photo);
        refuse(new Error('Offline'));
        await saving;

        expect(shownAtOnce).toBe(true);
        expect(marks.isFavourite(photo)).toBe(false);
        expect(toasts.error).toHaveBeenCalledWith('Could not save your favourites: Offline');
    });

    it('puts a rating back when the server refuses it', async () => {
        await setUp();
        api.rateFiles.mockRejectedValue(new Error('Offline'));

        await marks.rate(clip, 1);

        expect(marks.stars(clip)).toBe(4);
        expect(toasts.error).toHaveBeenCalledWith('Could not save the rating: Offline');
    });

    it('takes favourites and ratings for files of the library only, each with its own right', async () => {
        await setUp(ALL_RIGHTS.filter((right) => right !== Rights.favourites));
        expect(marks.canFavourite(photo)).toBe(false);
        expect(marks.canRate(photo)).toBe(true);

        await setUp(ALL_RIGHTS.filter((right) => right !== Rights.rateFiles));
        expect(marks.canFavourite(photo)).toBe(true);
        expect(marks.canRate(photo)).toBe(false);
        expect(marks.showsStars(photo)).toBe(false);
        expect(marks.showsStars(clip)).toBe(true);

        await setUp();
        expect(marks.canFavourite(photo) && marks.canRate(photo)).toBe(true);
        expect(marks.canFavourite(item('Media')) || marks.canRate(item('Media'))).toBe(false);
        const partial = item('Media/new.mp4.sfe-partial', { kind: 'video' });
        expect(marks.canFavourite(partial) || marks.canRate(partial)).toBe(false);
        TestBed.inject(ConfigService).place.set({ kind: 'connection', id: 3 } as never);
        expect(marks.canFavourite(photo) || marks.canRate(photo) || marks.showsStars(clip)).toBe(false);
    });

    it('lets a key through when the file can take only the other change', async () => {
        await setUp(ALL_RIGHTS.filter((right) => right !== Rights.rateFiles));

        expect(marks.runKey(key('3'), photo)).toBe(false);
        expect(marks.runKey(key('h'), photo)).toBe(true);
    });

    it('runs H and 0 to 5 in the viewer, and no other key', async () => {
        await setUp();

        expect(marks.runKey(key('h'), photo)).toBe(true);
        expect(marks.runKey(key('3'), photo)).toBe(true);
        expect(marks.runKey(key('0'), clip)).toBe(true);
        expect(marks.runKey(key('6'), photo)).toBe(false);
        expect(marks.runKey(key('h', { ctrlKey: true }), photo)).toBe(false);
        expect(marks.runKey(key('H', { shiftKey: true }), photo)).toBe(false);
        expect(marks.runKey(key('h'), item('Media'))).toBe(false);
        await settle();

        expect(api.setFavourites).toHaveBeenCalledWith({ paths: ['Media/photo.jpg'], favourite: true });
        expect(api.rateFiles).toHaveBeenCalledWith({ paths: ['Media/photo.jpg'], rating: 3 });
        expect(api.rateFiles).toHaveBeenCalledWith({ paths: ['Media/clip.mp4'], rating: 0 });
    });

    it('adds a selection to the favourites in one change, folders left out, and says how many', async () => {
        await setUp();

        await marks.setFavourite([photo, item('Media'), clip], true);

        expect(api.setFavourites).toHaveBeenCalledTimes(1);
        expect(api.setFavourites).toHaveBeenCalledWith({
            paths: ['Media/photo.jpg', 'Media/clip.mp4'],
            favourite: true,
        });
        expect(toasts.success).toHaveBeenCalledWith('2 files added to your favourites.');
    });

    it('offers Add to my favourites and a Rating submenu in the item menu, nothing for folders', async () => {
        await setUp();
        const commands = TestBed.inject(ItemCommands);

        const add = commands.entry('favourite', { item: photo, targets: [photo] });
        const remove = commands.entry('favourite', { item: clip, targets: [clip] });
        const several = commands.entry('favourite', { item: photo, targets: [photo, clip] });
        const rating = commands.entry('rating', { item: clip, targets: [clip] });
        const folder = commands.entry('favourite', { item: item('Media'), targets: [item('Media')] });

        expect(add?.label).toBe('Add to my favourites');
        expect(remove?.label).toBe('Remove from my favourites');
        expect(several?.label).toBe('Add to my favourites');
        expect(folder).toBeNull();
        const choices = rating!.submenu!();
        expect(choices.map((choice) => choice.label)).toEqual([
            'No rating',
            '1 star',
            '2 stars',
            '3 stars',
            '4 stars',
            '5 stars',
        ]);
        expect(choices.find((choice) => choice.checked)?.label).toBe('4 stars');

        choices[5].run!();
        await settle();
        expect(api.rateFiles).toHaveBeenCalledWith({ paths: ['Media/clip.mp4'], rating: 5 });
    });

    it('hides the Rating submenu without the right to rate', async () => {
        await setUp(ALL_RIGHTS.filter((right) => right !== Rights.rateFiles));

        expect(TestBed.inject(ItemCommands).entry('rating', { item: clip, targets: [clip] })).toBeNull();
    });

    it('shows a heart and five stars that change the file', async () => {
        await setUp();
        const fixture = TestBed.createComponent(HostComponent);
        const element: HTMLElement = fixture.nativeElement;
        fixture.detectChanges();
        const heart = element.querySelector<HTMLButtonElement>('.favourite-button')!;

        heart.click();
        await settle();
        fixture.detectChanges();
        element.querySelectorAll<HTMLButtonElement>('.rating-star')[2].click();
        await settle();
        fixture.detectChanges();

        expect(heart.classList).toContain('on');
        expect(heart.getAttribute('aria-pressed')).toBe('true');
        expect(element.querySelectorAll('.rating-star.on')).toHaveLength(3);
        expect(api.rateFiles).toHaveBeenCalledWith({ paths: ['Media/photo.jpg'], rating: 3 });
    });

    it('shows a rating read-only without the right to rate, and no stars for a file without one', async () => {
        await setUp(ALL_RIGHTS.filter((right) => right !== Rights.rateFiles));
        const fixture = TestBed.createComponent(HostComponent);
        const element: HTMLElement = fixture.nativeElement;
        fixture.componentInstance.file.set(clip);
        fixture.detectChanges();

        const stars = element.querySelector('.rating-stars.read-only')!;
        expect(stars.querySelectorAll('.rating-star.on')).toHaveLength(4);
        expect(stars.querySelector('button')).toBeNull();
        expect(stars.getAttribute('aria-label')).toBe(
            'Rated 4 out of 5 stars. The rating is the same for everyone in this space.',
        );

        fixture.componentInstance.file.set(photo);
        fixture.detectChanges();
        expect(element.querySelector('.rating-stars')).toBeNull();
    });
});
