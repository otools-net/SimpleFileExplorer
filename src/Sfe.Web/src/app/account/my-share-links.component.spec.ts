import { TestBed } from '@angular/core/testing';
import { Api } from '../core/api/api.service';
import { MyShareLinksComponent, ShareLinkPage } from './my-share-links.component';

describe('MyShareLinksComponent', () => {
    const link = (id: number) => ({
        id,
        tenantId: 1,
        path: `Media/Episode ${id}.mkv`,
        created: '2026-12-01T10:00:00Z',
        expires: '2026-12-01T22:00:00Z',
    });
    const pages: ShareLinkPage[] = [];
    const api = {
        ownShareLinks: vi.fn(async () => pages.shift()!),
        revokeOwnShareLink: vi.fn(async () => undefined),
    };

    beforeEach(() => {
        api.ownShareLinks.mockClear();
        api.revokeOwnShareLink.mockClear();
        TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    });

    afterEach(() => TestBed.resetTestingModule());

    async function create() {
        const fixture = TestBed.createComponent(MyShareLinksComponent);
        fixture.detectChanges();
        await fixture.whenStable();
        fixture.detectChanges();
        return fixture;
    }

    it('lists the links, revokes one, and asks for more pages', async () => {
        pages.push({ links: [link(2), link(1)], next: 1 }, { links: [link(0)], next: null });
        const fixture = await create();
        const element = fixture.nativeElement as HTMLElement;

        expect([...element.querySelectorAll('.share-link-path')].map((path) => path.textContent)).toEqual([
            'Media/Episode 2.mkv',
            'Media/Episode 1.mkv',
        ]);
        element.querySelector<HTMLButtonElement>('.share-link button')!.click();
        await fixture.whenStable();
        fixture.detectChanges();
        expect(api.revokeOwnShareLink).toHaveBeenCalledWith(2);
        expect(element.querySelectorAll('.share-link')).toHaveLength(1);

        [...element.querySelectorAll('button')].find((button) => button.textContent?.includes('Show more'))!.click();
        await fixture.whenStable();
        fixture.detectChanges();
        expect(api.ownShareLinks).toHaveBeenLastCalledWith(1);
        expect(element.querySelectorAll('.share-link')).toHaveLength(2);
    });

    it('says when no link works', async () => {
        pages.push({ links: [], next: null });
        const fixture = await create();

        expect((fixture.nativeElement as HTMLElement).textContent).toContain('No link works');
    });
});
