import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { mockApi, testProviders } from '../../../testing/fakes';
import { BrandedTitle, brandedTitle } from './branded-title';
import { Branding } from './branding.service';

describe('Branded title', () => {
    afterEach(() => {
        TestBed.resetTestingModule();
        localStorage.removeItem('sfe.branding');
    });

    it("ends the pages' titles with the server's name instead of SFE", () => {
        expect(brandedTitle('Sign in – SFE', 'Family photos')).toBe('Sign in – Family photos');
        expect(brandedTitle('Holidays – Administration – SFE', 'Home')).toBe('Holidays – Administration – Home');
        expect(brandedTitle('Sign in – SFE', null)).toBe('Sign in – SFE');
        expect(brandedTitle('Simple File Explorer', 'Home')).toBe('Simple File Explorer');
    });

    it('writes the title again when the name arrives', () => {
        TestBed.configureTestingModule({
            providers: [...testProviders(mockApi()), { provide: Title, useClass: BrandedTitle }],
        });
        const title = TestBed.inject(Title);
        title.setTitle('Dashboard – SFE');
        TestBed.tick();
        expect(document.title).toBe('Dashboard – SFE');

        TestBed.inject(Branding).show({ name: 'Home', accent: null, logo: null, background: null });
        TestBed.tick();

        expect(document.title).toBe('Dashboard – Home');
    });
});
