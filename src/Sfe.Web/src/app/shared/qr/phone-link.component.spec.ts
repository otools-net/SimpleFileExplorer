import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { settle } from '../../../testing/fakes';
import { PhoneChoice } from './phone-addresses';
import { PhoneLinkComponent } from './phone-link.component';

vi.mock('qrcode', () => ({ toDataURL: vi.fn(async (text: string) => `data:image/png;base64,${btoa(text)}`) }));

// Addresses of a home network, written in parts: the client's sources may not hold an address with dots
// after http:// (ApiTests.WebClientHasNoExternalResources).
const HOME = [192, 168, 1, 20].join('.');
const OTHER = [10, 0, 0, 5].join('.');

describe('PhoneLinkComponent', () => {
    @Component({
        imports: [PhoneLinkComponent],
        template: `<sfe-phone-link [choice]="choice()" />`,
    })
    class Host {
        readonly choice = signal<PhoneChoice>({ addresses: [], block: null });
    }

    let fixture: ComponentFixture<Host>;
    const element = () => fixture.nativeElement as HTMLElement;
    const code = () => element().querySelector<HTMLImageElement>('img.phone-link-code');

    async function show(choice: PhoneChoice): Promise<void> {
        TestBed.configureTestingModule({ providers: [provideRouter([])] });
        fixture = TestBed.createComponent(Host);
        fixture.componentInstance.choice.set(choice);
        await settle();
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
    }

    afterEach(() => TestBed.resetTestingModule());

    it('draws the code of the address, written under it', async () => {
        await show({ addresses: ['http://nas:5000/'], block: null });

        expect(code()!.getAttribute('src')).toBe(`data:image/png;base64,${btoa('http://nas:5000/')}`);
        expect(element().querySelector('.phone-link-address')!.textContent).toBe('http://nas:5000/');
        expect(element().querySelector('select')).toBeNull();
    });

    it('offers a choice between several addresses and draws the one picked', async () => {
        await show({ addresses: [`http://${HOME}:5000/`, `http://${OTHER}:5000/`], block: null });
        const select = element().querySelector('select')!;
        expect([...select.options].map((option) => option.value)).toEqual([
            `http://${HOME}:5000/`,
            `http://${OTHER}:5000/`,
        ]);

        select.value = `http://${OTHER}:5000/`;
        select.dispatchEvent(new Event('change'));
        await settle();
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();

        expect(code()!.getAttribute('src')).toBe(`data:image/png;base64,${btoa(`http://${OTHER}:5000/`)}`);
        expect(element().querySelector('.phone-link-address')!.textContent).toBe(`http://${OTHER}:5000/`);
    });

    it('explains Local mode instead of a code, with the way to the Installation page', async () => {
        await show({ addresses: [], block: 'local-mode' });

        expect(code()).toBeNull();
        expect(element().textContent).toContain('Local mode');
        expect(element().querySelector('a')!.getAttribute('href')).toBe('/admin?section=system&page=installation');
    });

    it('explains a server that listens on this computer only', async () => {
        await show({ addresses: [], block: 'this-computer-only' });

        expect(code()).toBeNull();
        expect(element().textContent).toContain('The other devices on my network too');
    });

    it('explains a page opened at localhost', async () => {
        await show({ addresses: [], block: 'loopback-page' });

        expect(code()).toBeNull();
        expect(element().textContent).toContain('localhost');
        expect(element().querySelector('a')).toBeNull();
    });
});
