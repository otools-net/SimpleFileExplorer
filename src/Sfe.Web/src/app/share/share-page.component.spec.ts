import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SharedItem, SharedSummary } from './share.models';
import { SharePageComponent } from './share-page.component';

const TOKEN = 'abcdefghijkABCDEFGHIJKLMNOPQRSTUVWXYZ012345';

function summary(changes: Partial<SharedSummary> = {}): SharedSummary {
    return {
        id: 7,
        name: 'Summer 2025',
        kind: 'folder',
        allowDownload: true,
        showSubfolders: true,
        downloadsLeft: null,
        expires: null,
        itemCount: 0,
        file: null,
        ...changes,
    };
}

const item = (name: string, kind: SharedItem['kind']): SharedItem => ({
    name,
    path: name,
    kind,
    extension: kind === 'directory' ? null : (name.split('.').pop() ?? null),
    size: kind === 'directory' ? null : 2048,
    modified: '2025-07-01T10:00:00Z',
});

describe('SharePageComponent', () => {
    let http: HttpTestingController;
    let fixture: ComponentFixture<SharePageComponent>;
    let element: HTMLElement;

    beforeEach(() => {
        window.location.hash = `#${TOKEN}`;
        TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
        http = TestBed.inject(HttpTestingController);
        fixture = TestBed.createComponent(SharePageComponent);
        element = fixture.nativeElement as HTMLElement;
    });

    afterEach(() => {
        // Only the guests' routes were called: anything else would be left unanswered here.
        http.verify();
        window.location.hash = '';
    });

    /** Answers the opening, then lists the share's top with `items`. */
    async function openWith(share: SharedSummary, items: SharedItem[]): Promise<void> {
        answer(http.expectOne('api/v1/shared/open'), { needsPassword: false, share });
        await settle();
        answer(
            http.expectOne((r) => r.url === `api/v1/shared/${share.id}/items`),
            { items, total: items.length, next: null },
        );
        await settle();
    }

    function answer(request: TestRequest, body: object): void {
        request.flush(body);
    }

    async function settle(): Promise<void> {
        for (let i = 0; i < 3; i++) {
            await fixture.whenStable();
            fixture.detectChanges();
        }
    }

    it('opens the link of the fragment, posting its token once, and lists the folder', async () => {
        fixture.detectChanges();
        const open = http.expectOne('api/v1/shared/open');

        expect(open.request.body).toEqual({ token: TOKEN, password: null });
        answer(open, { needsPassword: false, share: summary() });
        await settle();
        const items = http.expectOne((r) => r.url === 'api/v1/shared/7/items');
        expect(items.request.params.get('path')).toBe('');
        answer(items, { items: [item('Beach', 'directory'), item('Sea.jpg', 'image')], total: 2, next: null });
        await settle();

        expect(element.querySelector('h1')?.textContent).toContain('Summer 2025');
        expect(element.querySelector('[data-share-path="Beach"]')?.textContent).toContain('Beach');
        expect(element.querySelector('article[data-share-path="Sea.jpg"] img')?.getAttribute('src')).toBe(
            'api/v1/shared/7/thumbnail?path=Sea.jpg',
        );
        expect(element.querySelector<HTMLAnchorElement>('[data-share-zip]')?.getAttribute('href')).toBe(
            'api/v1/shared/7/zip',
        );
    });

    it('asks the password, opens with it, and says when it was wrong', async () => {
        fixture.detectChanges();
        answer(http.expectOne('api/v1/shared/open'), { needsPassword: true, share: null });
        await settle();
        expect(element.querySelector('[data-share-password]')).not.toBeNull();

        const input = element.querySelector<HTMLInputElement>('#share-password');
        input!.value = 'wrong pass';
        input!.dispatchEvent(new Event('input'));
        fixture.detectChanges();
        element.querySelector('form')!.dispatchEvent(new Event('submit'));
        const tried = http.expectOne('api/v1/shared/open');
        expect(tried.request.body).toEqual({ token: TOKEN, password: 'wrong pass' });
        tried.flush({ type: 'wrong-password', detail: 'The password is wrong.' }, { status: 403, statusText: 'No' });
        await settle();

        expect(element.querySelector('[role="alert"]')?.textContent).toContain('The password is wrong');
    });

    it('shows one page for a link that opens nothing', async () => {
        fixture.detectChanges();
        http.expectOne('api/v1/shared/open').flush({ type: 'share-gone' }, { status: 404, statusText: 'Not Found' });
        await settle();

        expect(element.querySelector('[data-share-gone]')?.textContent).toContain('Nothing to show at this link');
    });

    it('says the files are view only, and offers no download, when the share gives none', async () => {
        fixture.detectChanges();
        await openWith(summary({ allowDownload: false }), [item('Sea.jpg', 'image')]);

        expect(element.querySelector('[data-share-download-note]')?.textContent).toContain(
            "the owner of this link doesn't allow downloads",
        );
        expect(element.querySelector('[data-share-zip]')).toBeNull();
    });

    it('counts the downloads left, and offers none once they are used up', async () => {
        fixture.detectChanges();
        await openWith(summary({ downloadsLeft: 0 }), [item('Sea.jpg', 'image')]);

        expect(element.querySelector('[data-share-download-note]')?.textContent).toContain('allows no more downloads');
        expect(element.querySelector('[data-share-zip]')).toBeNull();
    });

    it('opens a sub-folder and goes back up by its crumb', async () => {
        fixture.detectChanges();
        await openWith(summary(), [item('Beach', 'directory')]);

        element.querySelector<HTMLButtonElement>('[data-share-path="Beach"]')!.click();
        const sub = http.expectOne((r) => r.url === 'api/v1/shared/7/items');
        expect(sub.request.params.get('path')).toBe('Beach');
        answer(sub, { items: [], total: 0, next: null });
        await settle();
        expect(element.querySelector('.share-crumb.current')?.textContent).toContain('Beach');
        expect(element.textContent).toContain('This folder is empty');

        element.querySelector<HTMLButtonElement>('button.share-crumb')!.click();
        answer(
            http.expectOne((r) => r.url === 'api/v1/shared/7/items'),
            { items: [], total: 0, next: null },
        );
        await settle();
        expect(element.querySelector('.share-crumbs')).toBeNull();
    });

    it("lists a collection's files page by page with its cursor, and says when it shows none", async () => {
        fixture.detectChanges();
        const collection = summary({ kind: 'collection', name: 'Holidays', itemCount: 2 });
        answer(http.expectOne('api/v1/shared/open'), { needsPassword: false, share: collection });
        await settle();
        const first = http.expectOne((r) => r.url === 'api/v1/shared/7/items');
        expect(first.request.params.get('after')).toBeNull();
        answer(first, { items: [{ ...item('Sea.jpg', 'image'), path: '12' }], total: 2, next: null, after: '5:12' });
        await settle();
        expect(element.querySelector('h1')?.textContent).toContain('Holidays');
        expect(element.querySelector('[data-share-path="12"]')?.textContent).toContain('Sea.jpg');

        fixture.componentInstance['loadMore']();
        const second = http.expectOne((r) => r.url === 'api/v1/shared/7/items');
        expect(second.request.params.get('after')).toBe('5:12');
        answer(second, { items: [{ ...item('Hill.jpg', 'image'), path: '3' }], total: 2, next: null, after: null });
        await settle();
        expect(element.querySelectorAll('article[data-share-path]').length).toBe(2);
        expect(element.querySelector<HTMLAnchorElement>('[data-share-zip]')?.getAttribute('href')).toBe(
            'api/v1/shared/7/zip',
        );
    });

    it('says that a collection has nothing to show', async () => {
        fixture.detectChanges();
        await openWith(summary({ kind: 'collection', name: 'Holidays' }), []);

        expect(element.textContent).toContain('This collection has no files to show');
    });
});
