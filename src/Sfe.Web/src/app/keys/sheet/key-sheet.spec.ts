import { TestBed } from '@angular/core/testing';
import { mockApi, settle, testProviders } from '../../../testing/fakes';
import { LISTING_KEYS } from '../../library/listing-key-bindings';
import { Shortcuts } from '../shortcuts.service';
import { GLOBAL_KEYS } from '../global-keys';
import { KeySheetComponent } from './key-sheet.component';
import { keyGroups } from './key-sheet-rows';
import { chordTexts } from './key-text';
import { shownAreas } from './sheet-areas';

function page(html: string): HTMLElement {
    const root = document.createElement('div');
    root.innerHTML = html;
    return root;
}

describe('shownAreas', () => {
    it('lists the listing and the global keys on the listing page', () => {
        expect(shownAreas(page('<sfe-library-page></sfe-library-page>'))).toEqual(['listing', 'global']);
    });

    it('lists the viewer and its player instead of the listing behind it', () => {
        const root = page(`<sfe-library-page><sfe-viewer><dialog open>
            <sfe-video-player></sfe-video-player></dialog></sfe-viewer></sfe-library-page>`);

        expect(shownAreas(root)).toEqual(['video', 'viewer', 'global']);
    });

    it('leaves out what a closed dialog holds', () => {
        const root = page(`<sfe-library-page><sfe-viewer><dialog>
            <sfe-audio-player></sfe-audio-player></dialog></sfe-viewer></sfe-library-page>`);

        expect(shownAreas(root)).toEqual(['listing', 'global']);
    });

    it('lists only the picture editor while it is open', () => {
        const root = page(`<sfe-viewer><dialog open></dialog></sfe-viewer>
            <sfe-image-editor><dialog open></dialog></sfe-image-editor>`);

        expect(shownAreas(root)).toEqual(['editor', 'global']);
    });
});

describe('chordTexts', () => {
    it('writes the modifiers that must be held, then the keys', () => {
        expect(chordTexts(LISTING_KEYS.deleteForGood, false)).toEqual(['Shift+Delete']);
        expect(chordTexts(LISTING_KEYS.parent, false)).toEqual(['Backspace', 'Alt+↑']);
        expect(chordTexts(GLOBAL_KEYS.palette, false)).toEqual(['Ctrl+K']);
    });

    it('writes a Mac’s modifiers as its keyboard has them', () => {
        expect(chordTexts(GLOBAL_KEYS.palette, true)).toEqual(['⌘K']);
        expect(chordTexts(LISTING_KEYS.details, true)).toEqual(['I', '⌥Enter']);
    });
});

describe('keyGroups', () => {
    it('gives every key of every area a description', () => {
        const groups = keyGroups(
            ['global', 'listing', 'viewer', 'slideshow', 'video', 'audio', 'text', 'editor'],
            false,
        );

        const missing = groups.flatMap((group) => group.rows.filter((row) => !row.label || !row.keys.length));

        expect(missing).toEqual([]);
        expect(groups.find((group) => group.area === 'editor')?.rows.map((row) => row.keys[0])).toContain('C');
    });
});

describe('KeySheetComponent', () => {
    beforeEach(() => {
        TestBed.configureTestingModule({ providers: testProviders(mockApi()) });
        HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
            this.open = true;
        };
    });

    afterEach(() => document.querySelectorAll('sfe-library-page').forEach((element) => element.remove()));

    it('opens with the keys of the page, and tells Shortcuts when it closes', async () => {
        document.body.append(document.createElement('sfe-library-page'));
        const shortcuts = TestBed.inject(Shortcuts);
        shortcuts.openSheet();
        const fixture = TestBed.createComponent(KeySheetComponent);
        fixture.detectChanges();
        await settle();

        const dialog = fixture.nativeElement.querySelector('dialog') as HTMLDialogElement;
        const areas = [...fixture.nativeElement.querySelectorAll('[data-area]')].map((group) =>
            (group as HTMLElement).getAttribute('data-area'),
        );
        dialog.close();
        dialog.dispatchEvent(new Event('close'));

        expect(areas).toEqual(['listing', 'global']);
        expect(fixture.nativeElement.textContent).toContain('Shift+Delete');
        expect(shortcuts.sheet()).toBe(false);
    });
});
