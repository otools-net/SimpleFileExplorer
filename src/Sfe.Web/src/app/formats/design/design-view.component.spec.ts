import { TestBed } from '@angular/core/testing';
import { fakeConfig, item, loadConfig, mockApi, testProviders } from '../../../testing/fakes';
import { FILE_SOURCE, FileSource } from '../file-source';
import { DesignViewComponent } from './design-view.component';

function source(library: boolean): FileSource {
    return {
        library,
        textFile: () => Promise.reject(new Error('not text')),
        original: (file) => `/raw/${file.path}`,
        download: (file) => `/raw/${file.path}?download=true`,
    };
}

async function create(path: string, { library = true, thumbnails = true } = {}) {
    const api = mockApi();
    TestBed.configureTestingModule({
        providers: [...testProviders(api), { provide: FILE_SOURCE, useValue: source(library) }],
    });
    await loadConfig(api, fakeConfig({ features: { thumbnails, trickplay: false } }));
    const fixture = TestBed.createComponent(DesignViewComponent);
    fixture.componentRef.setInput('item', item(path));
    fixture.detectChanges();
    return fixture;
}

function picture(fixture: Awaited<ReturnType<typeof create>>): HTMLImageElement | null {
    return (fixture.nativeElement as HTMLElement).querySelector('img');
}

describe('DesignViewComponent', () => {
    it("shows the server's picture of the file, then its thumbnail, then a sentence", async () => {
        const fixture = await create('Design/poster.psd');

        expect(picture(fixture)?.getAttribute('src')).toContain('api/v1/pictures/Design/poster.psd');
        picture(fixture)!.dispatchEvent(new Event('error'));
        fixture.detectChanges();
        expect(picture(fixture)?.getAttribute('src')).toContain('api/v1/thumbnails/Design/poster.psd');
        picture(fixture)!.dispatchEvent(new Event('error'));
        fixture.detectChanges();

        expect(picture(fixture)).toBeNull();
        expect(fixture.nativeElement.textContent).toContain('holds no picture that SFE can show');
        const download = (fixture.nativeElement as HTMLElement).querySelector('a[download]');
        expect(download?.getAttribute('href')).toBe('/raw/Design/poster.psd?download=true');
    });

    it('shows no picture without thumbnails or for a connection', async () => {
        expect(picture(await create('a.ai', { thumbnails: false }))).toBeNull();
        TestBed.resetTestingModule();
        expect(picture(await create('a.eps', { library: false }))).toBeNull();
    });
});
