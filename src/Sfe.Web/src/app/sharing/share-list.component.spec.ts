import { TestBed } from '@angular/core/testing';
import { ApiMock, fakeConfig, limitedConfig, loadConfig, mockApi, settle, testProviders } from '../../testing/fakes';
import { share } from '../../testing/shares';
import { Rights } from '../core/rights';
import { ShareListComponent, ShareListScope } from './share-list.component';
import { PublicSharePage, SharesConfig } from './share.models';
import { SharesApi } from './shares-api';

const ON: SharesConfig = { on: true, maxDays: 0, requirePassword: false, maxItems: 1000 };

let api: ApiMock;
let shares: Record<'mine' | 'space' | 'end' | 'endInSpace', ReturnType<typeof vi.fn>>;

async function create(scope: ShareListScope, pages: PublicSharePage[], config = fakeConfig({ shares: ON })) {
    api = mockApi();
    shares = {
        mine: vi.fn(async () => pages.shift()!),
        space: vi.fn(async () => pages.shift()!),
        end: vi.fn(async () => undefined),
        endInSpace: vi.fn(async () => undefined),
    };
    TestBed.configureTestingModule({ providers: testProviders(api, { provide: SharesApi, useValue: shares }) });
    await loadConfig(api, config);
    const fixture = TestBed.createComponent(ShareListComponent);
    fixture.componentRef.setInput('scope', scope);
    await render(fixture);
    return { fixture, element: fixture.nativeElement as HTMLElement };
}

async function render(fixture: { detectChanges(): void }): Promise<void> {
    fixture.detectChanges();
    await settle();
    fixture.detectChanges();
}

function rows(element: HTMLElement): string[] {
    return [...element.querySelectorAll('[data-share-row]')].map((row) => row.textContent!.replace(/\s+/g, ' ').trim());
}

afterEach(() => {
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
});

describe('ShareListComponent', () => {
    it("lists the account's links with their status and counts, page after page", async () => {
        const first = share({ id: 9, label: 'Trip', openCount: 3, downloadCount: 1, downloadLimit: 5 });
        const expired = share({ id: 8, status: 'expired', path: 'Media/old.jpg', kind: 'file', link: null });
        const gone = share({
            id: 2,
            status: 'ended',
            endReason: 'deleted',
            link: null,
            kind: 'items',
            path: null,
            itemCount: 4,
        });
        const { fixture, element } = await create('mine', [
            { shares: [first, expired], next: 8 },
            { shares: [gone], next: null },
        ]);

        expect(rows(element)[0]).toContain('Trip');
        expect(rows(element)[0]).toContain('Opened 3 times · 1 of 5 downloads');
        expect(rows(element)[0]).toContain('Works until');
        expect(rows(element)[1]).toContain('old.jpg');
        expect(rows(element)[1]).toContain('Expired on');
        element.querySelector<HTMLButtonElement>('[data-share-more]')!.click();
        await render(fixture);

        expect(shares.mine).toHaveBeenLastCalledWith(8);
        expect(rows(element)[2]).toContain('4 items');
        expect(rows(element)[2]).toContain('Ended, because what it shared was deleted.');
        const lastRow = element.querySelectorAll('[data-share-row]')[2];
        expect(lastRow.querySelector('[data-share-end]')).toBeNull();
        expect(lastRow.querySelector('[data-share-change]')).toBeNull();
    });

    it('ends a link after asking, and shows it ended', async () => {
        vi.spyOn(window, 'confirm').mockReturnValue(true);
        const { fixture, element } = await create('mine', [{ shares: [share()], next: null }]);

        element.querySelector<HTMLButtonElement>('[data-share-end]')!.click();
        await render(fixture);

        expect(shares.end).toHaveBeenCalledWith(7);
        expect(rows(element)[0]).toContain('Ended.');
        expect(element.querySelector('[data-share-copy]')).toBeNull();
    });

    it('opens the share dialog to change a link', async () => {
        const { element, fixture } = await create('mine', [{ shares: [share()], next: null }]);
        const dialog = fixture.debugElement.query((node) => node.name === 'sfe-share-dialog').componentInstance;
        const edit = vi.spyOn(dialog, 'edit').mockResolvedValue(undefined);

        element.querySelector<HTMLButtonElement>('[data-share-change]')!.click();

        expect(edit).toHaveBeenCalledWith(share());
    });

    it("says the links are paused while the space's public links are off", async () => {
        const { element } = await create(
            'mine',
            [{ shares: [share()], next: null }],
            fakeConfig({ shares: { ...ON, on: false } }),
        );

        expect(element.querySelector('[data-shares-off]')!.textContent).toContain('An administrator of the space');
        expect(rows(element)[0]).toContain('Paused, because public links are off in this space.');
    });

    it("leads the space's administrators to the setting that turns public links on", async () => {
        const { element } = await create(
            'space',
            [{ shares: [share({ owner: 'sam', link: null })], next: null }],
            fakeConfig({ shares: { ...ON, on: false } }),
        );

        const link = element.querySelector<HTMLAnchorElement>('[data-shares-off] a')!;
        expect(link.textContent).toBe('public link settings');
        expect(link.getAttribute('href')).toBe('/admin?section=access&page=shareSettings');
    });

    it("shows administrators who made each link, every space's for server administrators", async () => {
        vi.spyOn(window, 'confirm').mockReturnValue(true);
        const { fixture, element } = await create('space', [
            { shares: [share({ owner: 'sam', link: null })], next: null },
            { shares: [], next: null },
        ]);

        expect(rows(element)[0]).toContain('Made by sam');
        expect(element.querySelector('[data-share-change]')).toBeNull();
        element.querySelector<HTMLButtonElement>('[data-share-end]')!.click();
        await render(fixture);
        expect(shares.endInSpace).toHaveBeenCalledWith(7);

        element.querySelector<HTMLInputElement>('[data-all-spaces]')!.click();
        await render(fixture);
        expect(shares.space).toHaveBeenLastCalledWith(null, true);
    });

    it('offers every space only to server administrators', async () => {
        const config = limitedConfig([Rights.browse, Rights.manageShares], { shares: ON });
        const { element } = await create('space', [{ shares: [], next: null }], config);

        expect(element.querySelector('[data-all-spaces]')).toBeNull();
        expect(element.textContent).toContain('Nobody in this space has made a link yet.');
    });

    it("names a link to a collection by the collection's name, or says that the collection is gone", async () => {
        const album = share({ id: 5, kind: 'collection', path: null, collectionId: 3, collectionName: 'Holidays' });
        const gone = share({ id: 4, kind: 'collection', path: null, collectionId: 2, collectionName: null });
        const { element } = await create('mine', [{ shares: [album, gone], next: null }]);

        expect(rows(element)[0]).toContain('Holidays');
        expect(rows(element)[0]).toContain('The collection “Holidays”');
        expect(rows(element)[1]).toContain('A collection that is no longer there');
    });
});
