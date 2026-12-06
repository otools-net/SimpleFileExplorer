import { TestBed } from '@angular/core/testing';
import { entryOf, usableIds } from '../../../testing/menus';
import { ItemProperties, LibraryItem } from '../../core/models/models';
import { PropertyJob } from '../file.models';
import { Rights } from '../../core/rights';
import {
    ApiMock,
    buttonNamed,
    fakeConfig,
    item,
    limitedConfig,
    loadConfig,
    mockApi,
    settle,
    tag,
    testProviders,
} from '../../../testing/fakes';
import { ItemMenu } from '../commands/item-menu';
import { PropertiesDialog } from './properties.dialog';

let api: ApiMock;

const photo = item('Media/beach.jpg', { size: 2_500_000, width: 4000, height: 3000, tags: [tag('Sea')] });
const folder = item('Media/Holidays', { kind: 'directory' });

function properties(of: LibraryItem, overrides: Partial<ItemProperties> = {}): ItemProperties {
    return {
        item: of,
        details: {
            path: of.path,
            name: of.name,
            isFolder: of.kind === 'directory',
            size: of.size,
            created: '2024-01-02T03:04:05Z',
            modified: '2025-06-07T08:09:10Z',
            accessed: null,
            hidden: false,
            readOnly: true,
            isLink: false,
        },
        canChecksum: true,
        ...overrides,
    };
}

function job(overrides: Partial<PropertyJob> = {}): PropertyJob {
    return {
        id: 'c'.repeat(32),
        kind: 'count',
        path: 'Media/Holidays',
        algorithm: null,
        done: false,
        files: 0,
        folders: 0,
        bytes: 0,
        total: null,
        leftOut: 0,
        capped: false,
        checksum: null,
        error: null,
        ...overrides,
    };
}

async function open(of: LibraryItem, answer = properties(of), prepare: (api: ApiMock) => void = () => {}) {
    api = mockApi();
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, fakeConfig());
    api.properties.mockResolvedValue(answer);
    prepare(api);
    const fixture = TestBed.createComponent(PropertiesDialog);
    await fixture.whenStable();
    await fixture.componentInstance.open(of);
    await settle();
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
}

afterEach(() => vi.restoreAllMocks());

describe('PropertiesDialog', () => {
    it("shows a file's size, dates, attributes, what the index knows and its tags", async () => {
        const { element } = await open(photo);

        const text = element.textContent!;
        expect(api.properties).toHaveBeenCalledWith('Media/beach.jpg');
        expect(text).toContain('JPG image');
        expect(text).toContain('2.4 MB (2,500,000 bytes)');
        expect(text).toContain('read-only');
        expect(text).toContain('4000×3000');
        expect(text).toContain('Sea');
        expect(text).toContain('Root / Media');
    });

    it("reads a photo's details from the file, and doesn't ask for a document's", async () => {
        const { fixture, element } = await open(photo, properties(photo), (mock) =>
            mock.photoProperties.mockResolvedValue({
                takenAt: '2024-07-14T10:30:15',
                takenAtOffset: 60,
                cameraMake: 'FUJIFILM',
                cameraModel: 'X100V',
                lens: 'XF23mmF2 R WR',
                exposureSeconds: 0.004,
                fNumber: 2.8,
                iso: 3200,
                focalLength: 23,
                latitude: 38.714,
                longitude: -9.139333,
                title: 'Tram in Lisbon',
                keywords: ['tram', 'Lisbon'],
                fromFile: true,
            }),
        );
        await settle();
        fixture.detectChanges();

        const details = element.querySelector('.photo-details')!.textContent!;
        expect(api.photoProperties).toHaveBeenCalledWith('Media/beach.jpg', expect.any(AbortSignal));
        expect(details).toContain('Photo details');
        expect(element.querySelector('.photo-taken')!.textContent).toContain('(UTC+01:00)');
        expect(details).toContain('FUJIFILM X100V');
        expect(details).toContain('XF23mmF2 R WR');
        expect(details).toContain('1/250 s · f/2.8 · 23 mm · ISO 3200');
        expect(details).toContain('38.71400° N, 9.13933° W');
        expect(details).toContain('tram, Lisbon');
        expect(details).not.toContain('from the index');

        const text = item('Notes/todo.txt', { kind: 'file' });
        TestBed.resetTestingModule();
        const other = await open(text);
        expect(api.photoProperties).not.toHaveBeenCalled();
        expect(other.element.querySelector('.photo-details')).toBeNull();
    });

    it('says when the details come from the index, and when the file holds none', async () => {
        const answer = {
            takenAt: null,
            takenAtOffset: null,
            cameraMake: null,
            cameraModel: null,
            lens: null,
            exposureSeconds: null,
            fNumber: null,
            iso: null,
            focalLength: null,
            latitude: null,
            longitude: null,
            title: null,
            keywords: [],
            fromFile: true,
        };
        const empty = await open(photo, properties(photo), (mock) => mock.photoProperties.mockResolvedValue(answer));
        expect(empty.element.textContent).toContain('This file holds no date, camera or place.');

        TestBed.resetTestingModule();
        const clip = item('Media/clip.mp4', { kind: 'video' });
        const kept = await open(clip, properties(clip), (mock) =>
            mock.photoProperties.mockResolvedValue({ ...answer, cameraModel: 'Pixel 6', fromFile: false }),
        );
        expect(kept.element.textContent).toContain('Video details');
        expect(kept.element.textContent).toContain('Pixel 6');
        expect(kept.element.textContent).toContain('so these details come from the index');
    });

    it('computes the checksum asked for', async () => {
        const { fixture, element } = await open(photo);
        api.startChecksum.mockResolvedValue(
            job({ kind: 'checksum', path: photo.path, algorithm: 'md5', total: 2_500_000 }),
        );
        api.propertyJob.mockResolvedValue(
            job({ kind: 'checksum', path: photo.path, algorithm: 'md5', done: true, checksum: 'ab'.repeat(16) }),
        );

        const select = element.querySelector<HTMLSelectElement>('#checksum-algorithm')!;
        select.value = 'md5';
        select.dispatchEvent(new Event('change'));
        buttonNamed(element, 'Compute')!.click();
        await settle(500);
        fixture.detectChanges();

        expect(api.startChecksum).toHaveBeenCalledWith('Media/beach.jpg', 'md5');
        expect(element.querySelector('.properties-checksum code')!.textContent).toBe('ab'.repeat(16));
    });

    it('offers no checksum to those who may not download the file', async () => {
        const { element } = await open(photo, properties(photo, { canChecksum: false }));

        expect(buttonNamed(element, 'Compute')).toBeUndefined();
    });

    it("shows a folder's totals from the index, then counts it on the disk", async () => {
        const { fixture, element } = await open(folder, properties(folder), (mock) =>
            mock.folderTotals.mockResolvedValue({ indexed: true, files: 12, folders: 2, bytes: 3 * 1024 * 1024 }),
        );
        expect(element.textContent).toContain('In the index: 12 files, 2 folders, 3 MB');

        api.countFolder.mockResolvedValue(job());
        api.propertyJob.mockResolvedValue(
            job({ done: true, files: 13, folders: 2, bytes: 4 * 1024 * 1024, leftOut: 1 }),
        );
        buttonNamed(element, 'Count on disk')!.click();
        await settle(500);
        fixture.detectChanges();

        expect(api.countFolder).toHaveBeenCalledWith('Media/Holidays');
        expect(element.textContent).toContain('On the disk: 13 files, 2 folders, 4 MB.');
        expect(element.textContent).toContain('1 link or unreadable folder was left out.');
    });

    it('tells what the session may do, why not, the folder a rule is set on and what the disk allows', async () => {
        const access: ItemProperties['access'] = {
            actions: [
                { action: 'open', allowed: true },
                { action: 'saveOver', allowed: false, reason: 'fileReadOnly' },
                { action: 'rename', allowed: false, reason: 'rule' },
            ],
            ruleFolder: 'Media',
            disk: null,
        };
        const { element } = await open(photo, properties(photo, { access }));

        const lines = [...element.querySelectorAll('.access-lines li')];
        expect(lines.map((line) => line.getAttribute('data-action'))).toEqual(['open', 'saveOver', 'rename']);
        expect(lines[0].classList.contains('refused')).toBe(false);
        expect(lines[1].querySelector('.access-reason')!.textContent).toBe('The disk marks the file read-only.');
        expect(lines[2].querySelector('.access-reason')!.textContent).toBe("A folder rule doesn't allow it here.");
        expect(element.querySelector('.access-rule')!.textContent).toBe('Set on Root / Media.');
        expect(element.querySelector('.access-disk')!.textContent).toBe("Takes changes in the file's folder.");
    });

    it("tells a folder the disk refuses, without a rule's line when no rule applies", async () => {
        const access: ItemProperties['access'] = {
            actions: [{ action: 'createInside', allowed: false, reason: 'diskReadOnly' }],
            ruleFolder: null,
            disk: 'diskReadOnly',
        };
        const { element } = await open(folder, properties(folder, { access }), (mock) =>
            mock.folderTotals.mockResolvedValue({ indexed: true, files: 0, folders: 0, bytes: 0 }),
        );

        expect(element.querySelector('.access-rule')).toBeNull();
        expect(element.querySelector('.access-disk')!.textContent).toBe('The disk is mounted read-only.');
        expect(element.querySelector('.access-lines')!.textContent).toContain('Add files and folders to it');
    });

    it('stops what runs when it closes', async () => {
        const { fixture, element } = await open(photo);
        api.startChecksum.mockResolvedValue(
            job({ kind: 'checksum', path: photo.path, algorithm: 'sha256', total: 2_500_000 }),
        );
        api.cancelPropertyJob.mockResolvedValue(undefined);
        buttonNamed(element, 'Compute')!.click();
        await settle();

        element.querySelector('dialog')!.dispatchEvent(new Event('close'));
        await settle();

        expect(api.cancelPropertyJob).toHaveBeenCalledWith('c'.repeat(32));
        expect(fixture).toBeTruthy();
    });
});

describe('Properties in the item menu', () => {
    it('opens the menu for everyone who browses, with Properties', async () => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, limitedConfig([Rights.browse, Rights.viewFiles]));
        const menu = TestBed.inject(ItemMenu);

        expect(menu.hasActions(photo)).toBe(true);
        expect(usableIds(menu.entries(photo))).toEqual(['newTab', 'properties']);
        expect(entryOf(menu.entries(photo), 'properties').shortcut).toBe('Alt+Enter');
    });
});
