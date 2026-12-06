import { TestBed } from '@angular/core/testing';
import { item } from '../../../testing/fakes';
import { FILE_SOURCE, FileSource } from '../file-source';
import { MAX_WORD_BYTES, WordViewComponent } from './word-view.component';

const renderAsync = vi.fn();
vi.mock('docx-preview', () => ({ renderAsync: (...args: unknown[]) => renderAsync(...args) }));

const source: FileSource = {
    library: true,
    textFile: () => Promise.reject(new Error('not text')),
    original: (file) => `/api/v1/files/raw/${file.path}`,
    download: (file) => `/api/v1/files/raw/${file.path}?download=true`,
};

async function shown(size = 2048) {
    TestBed.configureTestingModule({ providers: [{ provide: FILE_SOURCE, useValue: source }] });
    const fixture = TestBed.createComponent(WordViewComponent);
    fixture.componentRef.setInput('item', item('Documents/report.docx', { size }));
    fixture.detectChanges();
    await vi.waitFor(() => {
        fixture.detectChanges();
        expect(fixture.nativeElement.querySelector('.word-view-note')).toBeNull();
    });
    return fixture.nativeElement as HTMLElement;
}

describe('WordViewComponent', () => {
    beforeEach(() => {
        renderAsync.mockReset();
        vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(new Blob(['PK'])));
    });

    afterEach(() => vi.restoreAllMocks());

    it("shows the document's pages, without what would run or load from another site", async () => {
        renderAsync.mockImplementation((_data: Blob, body: HTMLElement, styles: HTMLElement) => {
            styles.innerHTML = '<style>.docx { background: url(https://example.com/x.png) }</style>';
            body.innerHTML =
                '<section class="docx"><p>Mountain hut report</p><script>alert(1)</script>' +
                '<img src="https://example.com/track.png"><a href="https://example.com/hut">hut</a></section>';
            return Promise.resolve({});
        });

        const host = await shown();

        expect(host.textContent).toContain('Mountain hut report');
        expect(host.querySelector('script')).toBeNull();
        expect(host.querySelector('img')?.hasAttribute('src')).toBe(false);
        expect(host.querySelector('a')?.getAttribute('target')).toBe('_blank');
        expect(host.querySelector('style')?.textContent).not.toContain('example.com');
        expect(renderAsync.mock.calls[0][3]).toMatchObject({ useBase64URL: true, renderAltChunks: false });
    });

    it('says so when the document cannot be read', async () => {
        renderAsync.mockRejectedValue(new Error('not a docx'));
        TestBed.configureTestingModule({ providers: [{ provide: FILE_SOURCE, useValue: source }] });
        const fixture = TestBed.createComponent(WordViewComponent);
        fixture.componentRef.setInput('item', item('Documents/broken.docx'));
        fixture.detectChanges();

        await vi.waitFor(() => {
            fixture.detectChanges();
            expect(fixture.nativeElement.textContent).toContain('SFE could not show this document');
        });
    });

    it('leaves a document too large to read in the browser to be downloaded', () => {
        TestBed.configureTestingModule({ providers: [{ provide: FILE_SOURCE, useValue: source }] });
        const fixture = TestBed.createComponent(WordViewComponent);
        fixture.componentRef.setInput('item', item('Documents/big.docx', { size: MAX_WORD_BYTES + 1 }));
        fixture.detectChanges();
        fixture.detectChanges();

        expect(fixture.nativeElement.textContent).toContain('is larger than 50 MB');
        expect(renderAsync).not.toHaveBeenCalled();
        expect(fetch).not.toHaveBeenCalled();
    });
});
