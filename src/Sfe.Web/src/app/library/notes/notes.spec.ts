import { TestBed } from '@angular/core/testing';
import { FileNote, LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { MarkdownLinks } from '../../formats/markdown/markdown';
import {
    ApiMock,
    fakeConfig,
    item,
    limitedConfig,
    loadConfig,
    mockApi,
    settle,
    testProviders,
} from '../../../testing/fakes';
import { FileNoteComponent } from './file-note.component';
import { FileNotes, MAX_NOTE_LENGTH } from './file-notes.service';
import { noteFirstLine, renderNote } from './note-render';
import { ViewerNoteComponent, VIEWER_NOTE_KEY } from './viewer-note.component';

const links: MarkdownLinks = {
    file: (path) => `/files/${path}`,
    view: (path) => `/view?path=${path}`,
    folder: (path) => `./?path=${path}`,
    viewable: () => true,
};

function render(text: string): HTMLElement {
    const host = document.createElement('div');
    host.append(renderNote(text, 'Media/beach.jpg', links));
    return host;
}

describe('renderNote', () => {
    it('keeps no HTML, script nor event handler of its own', () => {
        const host = render('<script>alert(1)</script>\n\n<img src=x onerror="alert(2)">\n\n<b>bold</b> **real**');

        expect(host.querySelector('script')).toBeNull();
        expect(host.querySelector('img')).toBeNull();
        expect(host.querySelector('b')).toBeNull();
        expect(host.querySelector('strong')?.textContent).toBe('real');
        expect(host.querySelector('[onerror]')).toBeNull();
    });

    it('turns dangerous links into text and opens the others in a new tab', () => {
        const host = render('[a](javascript:alert(1)) [b](https://example.com/x) [c](notes.txt) [d](#top)');
        const anchors = new Map([...host.querySelectorAll('a')].map((one) => [one.textContent, one]));
        const [site, file, anchor] = ['b', 'c', 'd'].map((text) => anchors.get(text)!);

        expect([...host.querySelectorAll('a[href^="javascript"]')]).toEqual([]);
        expect(anchors.get('a')?.hasAttribute('href') ?? false).toBe(false);
        expect(site.target).toBe('_blank');
        expect(site.rel).toContain('noreferrer');
        expect(file.getAttribute('href')).toBe('/view?path=Media/notes.txt');
        expect(file.target).toBe('_blank');
        expect(file.dataset['path']).toBeUndefined();
        expect(anchor.hasAttribute('href')).toBe(false);
    });

    it('never shows a picture of another site, and shows those of the library', () => {
        const host = render('![remote](https://tracker/pixel.png) ![local](sea.jpg)');
        const images = [...host.querySelectorAll('img')];

        expect(images.map((image) => image.getAttribute('src'))).toEqual(['/files/Media/sea.jpg']);
        expect(host.querySelector('.md-blocked-image')?.textContent).toContain('tracker');
    });

    it('gives headings no id', () => {
        expect(render('# Title').querySelector('h1')?.id).toBe('');
    });
});

describe('noteFirstLine', () => {
    it('takes the first line with its marks off', () => {
        expect(noteFirstLine('\n# A **day** at [the sea](sea.md)\nmore')).toBe('A day at the sea');
        expect(noteFirstLine('- one\n- two')).toBe('one');
    });
});

const photo = item('Media/beach.jpg');

function note(text: string | null, author: string | null = 'Ana'): FileNote {
    return { path: photo.path, text, author, updatedAt: text ? '2026-12-07T10:30:00Z' : null };
}

async function setUp(rights?: string[]): Promise<ApiMock> {
    const api = mockApi();
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, rights ? limitedConfig(rights) : fakeConfig());
    return api;
}

async function fileNote(of: LibraryItem, initial?: FileNote | null) {
    const fixture = TestBed.createComponent(FileNoteComponent);
    fixture.componentRef.setInput('item', of);
    if (initial !== undefined) fixture.componentRef.setInput('initial', initial);
    const element = fixture.nativeElement as HTMLElement;
    const show = async () => {
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
    };
    await show();
    return { element, show };
}

function button(element: HTMLElement, text: string): HTMLButtonElement {
    const found = [...element.querySelectorAll('button')].find((one) => one.textContent?.trim() === text);
    if (!found) throw new Error(`No button “${text}”`);
    return found;
}

describe('FileNoteComponent', () => {
    afterEach(() => localStorage.clear());

    it('shows the description given, with who wrote it', async () => {
        await setUp();
        const { element } = await fileNote(photo, note('A day at the **beach**'));

        expect(element.querySelector('.note-body strong')?.textContent).toBe('beach');
        expect(element.querySelector('.note-byline')?.textContent).toContain('Ana');
    });

    it('reads the description of a file known to have one', async () => {
        const api = await setUp();
        api.fileNote.mockResolvedValue(note('Read from the server'));

        const { element } = await fileNote({ ...photo, described: true });

        expect(api.fileNote).toHaveBeenCalledWith(photo.path, expect.any(AbortSignal));
        expect(element.querySelector('.note-body')?.textContent).toContain('Read from the server');
    });

    it('writes a description in place and keeps it for the other views', async () => {
        const api = await setUp();
        api.setFileNote.mockResolvedValue(note('New text'));
        const { element, show } = await fileNote(photo, null);

        button(element, 'Add a description').click();
        await show();
        const editor = element.querySelector('textarea')!;
        editor.value = 'New text';
        editor.dispatchEvent(new Event('input'));
        await show();
        button(element, 'Save').click();
        await show();

        expect(api.setFileNote).toHaveBeenCalledWith(photo.path, 'New text');
        expect(element.querySelector('textarea')).toBeNull();
        expect(element.querySelector('.note-body')?.textContent).toContain('New text');
        expect(TestBed.inject(FileNotes).isDescribed(photo)).toBe(true);
    });

    it('refuses a text over the limit before asking the server', async () => {
        const api = await setUp();
        const { element, show } = await fileNote(photo, note('Short'));

        button(element, 'Edit').click();
        await show();
        const editor = element.querySelector('textarea')!;
        editor.value = 'x'.repeat(MAX_NOTE_LENGTH + 1);
        editor.dispatchEvent(new Event('input'));
        await show();

        expect(button(element, 'Save').disabled).toBe(true);
        expect(element.querySelector('.form-error')?.textContent).toContain('10');
        expect(api.setFileNote).not.toHaveBeenCalled();
    });

    it('offers no writing without the right', async () => {
        await setUp([Rights.browse]);
        const { element } = await fileNote(photo, null);

        expect(element.querySelector('button')).toBeNull();
    });
});

describe('ViewerNoteComponent', () => {
    afterEach(() => localStorage.clear());

    async function strip(of: LibraryItem | null) {
        const fixture = TestBed.createComponent(ViewerNoteComponent);
        fixture.componentRef.setInput('item', of);
        const element = fixture.nativeElement as HTMLElement;
        const show = async () => {
            fixture.detectChanges();
            await settle();
            fixture.detectChanges();
        };
        await show();
        return { element, show };
    }

    it('shows nothing for a file without a description', async () => {
        await setUp();
        const { element } = await strip(photo);

        expect(element.querySelector('.viewer-note')).toBeNull();
    });

    it('folds the description to its first line, and remembers it opened', async () => {
        const api = await setUp();
        api.fileNote.mockResolvedValue(note('First line\n\nSecond paragraph'));
        const { element, show } = await strip({ ...photo, described: true });

        expect(element.querySelector('.note-preview')?.textContent).toBe('First line');
        expect(element.querySelector('sfe-file-note')).toBeNull();
        element.querySelector<HTMLButtonElement>('.note-toggle')!.click();
        await show();

        expect(element.querySelector('.note-body')?.textContent).toContain('Second paragraph');
        expect(localStorage.getItem(VIEWER_NOTE_KEY)).toBe('open');
    });
});
