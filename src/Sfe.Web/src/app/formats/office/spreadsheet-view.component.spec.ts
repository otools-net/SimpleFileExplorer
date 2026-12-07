import { TestBed } from '@angular/core/testing';
import * as XLSX from 'xlsx';
import { item } from '../../../testing/fakes';
import { FILE_SOURCE, FileSource } from '../file-source';
import { MAX_SPREADSHEET_BYTES, SpreadsheetViewComponent } from './spreadsheet-view.component';

/** Replaces SheetJS's `read` for a test (a file it refuses); null: SheetJS's own. */
let failure: Error | null = null;
vi.mock('xlsx', async (original) => {
    const actual = await original<typeof XLSX>();
    return {
        ...actual,
        read: (...args: Parameters<typeof XLSX.read>) => {
            if (failure) throw failure;
            return actual.read(...args);
        },
    };
});

const source: FileSource = {
    library: true,
    textFile: () => Promise.reject(new Error('not text')),
    original: (file) => `/api/v1/files/raw/${file.path}`,
    download: (file) => `/api/v1/files/raw/${file.path}?download=true`,
};

function budget(): ArrayBuffer {
    const book = XLSX.utils.book_new();
    const costs = XLSX.utils.aoa_to_sheet([
        ['What', 'Cost'],
        ['Hut', 180],
        ["The hut's page", ''],
    ]);
    costs['A3'].l = { Target: 'https://example.com/hut' };
    XLSX.utils.book_append_sheet(book, costs, 'Costs');
    XLSX.utils.book_append_sheet(
        book,
        XLSX.utils.aoa_to_sheet([
            ['Name', 'Nights'],
            ['Ana', 3],
        ]),
        'People',
    );
    return XLSX.write(book, { type: 'array', bookType: 'xlsx' }) as ArrayBuffer;
}

function create(path: string, size = 2048) {
    TestBed.configureTestingModule({ providers: [{ provide: FILE_SOURCE, useValue: source }] });
    const fixture = TestBed.createComponent(SpreadsheetViewComponent);
    fixture.componentRef.setInput('item', item(path, { size }));
    fixture.detectChanges();
    return fixture;
}

async function settled(fixture: ReturnType<typeof create>, text: string): Promise<HTMLElement> {
    await vi.waitFor(() => {
        fixture.detectChanges();
        expect(fixture.nativeElement.textContent).toContain(text);
    });
    return fixture.nativeElement as HTMLElement;
}

describe('SpreadsheetViewComponent', () => {
    beforeEach(() => {
        failure = null;
        vi.spyOn(globalThis, 'fetch').mockImplementation(() => Promise.resolve(new Response(budget())));
    });

    afterEach(() => vi.restoreAllMocks());

    it('shows the first sheet as a table, the others a tab away', async () => {
        const fixture = create('Documents/budget.xlsx');
        const host = await settled(fixture, 'Hut');

        const tabs = [...host.querySelectorAll<HTMLButtonElement>('.spreadsheet-tab')];
        expect(tabs.map((tab) => tab.textContent?.trim())).toEqual(['Costs', 'People']);
        expect(tabs[0].getAttribute('aria-pressed')).toBe('true');
        expect([...host.querySelectorAll('thead th')].map((th) => th.textContent?.trim())).toEqual(['', 'A', 'B']);
        expect(host.querySelector('td.numeric')?.textContent?.trim()).toBe('180');
        const link = host.querySelector('td a')!;
        expect(link.getAttribute('href')).toBe('https://example.com/hut');
        expect(link.getAttribute('target')).toBe('_blank');
        expect(link.getAttribute('rel')).toBe('noopener noreferrer');

        tabs[1].click();
        await settled(fixture, 'Ana');
        expect(host.textContent).not.toContain('Hut');
        expect(fetch).toHaveBeenCalledWith('/api/v1/files/raw/Documents/budget.xlsx', expect.anything());
    });

    it('says so when the spreadsheet is protected by a password', async () => {
        failure = new Error('File is password-protected');
        await settled(create('Documents/secret.xlsx'), 'protected by a password');
    });

    it('says so when the spreadsheet cannot be read', async () => {
        failure = new Error('CFB file size 11 < 512');
        await settled(create('Documents/broken.xls'), 'SFE could not show this spreadsheet');
    });

    it('leaves a spreadsheet too large to read in the browser to be downloaded', () => {
        const fixture = create('Documents/big.xlsx', MAX_SPREADSHEET_BYTES + 1);
        fixture.detectChanges();

        expect(fixture.nativeElement.textContent).toContain('is larger than 20 MB');
        expect(fetch).not.toHaveBeenCalled();
    });
});
