import { Component, computed, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiError } from '../../core/api/api.service';
import { ApiMock, buttonNamed, mockApi, settle, testProviders } from '../../../testing/fakes';
import { SettingsForm } from '../../settings/settings-form.service';
import { BrandingSetupComponent } from './branding-setup.component';

describe('Branding setup', () => {
    @Component({ imports: [BrandingSetupComponent], template: `<sfe-branding-setup />` })
    class Host {}

    /** The settings form as far as the component looks: the accent's control, loaded, unsaved changes. */
    class FormStub {
        readonly loaded = signal(true);
        readonly unsaved = signal(false);
        readonly changed = computed(() => this.unsaved());
        readonly values = signal<Record<string, string>>({ 'branding.accent': '' });
        control(key: string): string {
            return this.values()[key] ?? '';
        }
        setControl(key: string, value: string): void {
            this.values.update((values) => ({ ...values, [key]: value }));
        }
    }

    const NONE = { name: null, accent: null, logo: null, background: null };
    let api: ApiMock;
    let form: FormStub;
    let fixture: ComponentFixture<Host>;
    const element = () => fixture.nativeElement as HTMLElement;
    const text = () => element().textContent!.replace(/\s+/g, ' ').trim();

    async function create(): Promise<void> {
        fixture = TestBed.createComponent(Host);
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
    }

    beforeEach(() => {
        api = mockApi();
        api.branding.mockResolvedValue(NONE);
        form = new FormStub();
        TestBed.configureTestingModule({
            providers: [...testProviders(api), { provide: SettingsForm, useValue: form }],
        });
    });

    afterEach(() => {
        TestBed.resetTestingModule();
        localStorage.removeItem('sfe.branding');
    });

    it('previews the shade of each theme, saying when it had to change the colour', async () => {
        form.setControl('branding.accent', '#1a237e');
        await create();

        expect(element().querySelector('[data-preview="dark"]')!.textContent).toContain(
            'too dark to stand out on the dark theme, so SFE uses the lighter shade #5a61a2',
        );
        expect(element().querySelector('[data-preview="light"]')!.textContent).toContain(
            'This colour stands out on the light theme.',
        );
    });

    it('fills the field from the picker, and empties it for SFE’s own colour', async () => {
        await create();
        expect(buttonNamed(element(), "Use SFE's colour")!.disabled).toBe(true);

        const picker = element().querySelector<HTMLInputElement>('[data-accent-picker]')!;
        picker.value = '#2f6fe0';
        picker.dispatchEvent(new Event('input'));
        fixture.detectChanges();
        expect(form.control('branding.accent')).toBe('#2f6fe0');

        buttonNamed(element(), "Use SFE's colour")!.click();
        fixture.detectChanges();
        expect(form.control('branding.accent')).toBe('');
    });

    it('says how to write a colour that it cannot read', async () => {
        form.setControl('branding.accent', 'blue');
        await create();

        expect(element().querySelector('[data-colour-error]')!.textContent).toContain('# followed by six');
    });

    it('sends a logo chosen, shows it, and shows why one is refused', async () => {
        await create();
        const logo = 'api/v1/branding/logo?v=1-2';
        api.setBrandingPicture.mockResolvedValueOnce({ ...NONE, logo });
        const input = element().querySelector<HTMLInputElement>('[data-picture="logo"] input[type="file"]')!;
        const file = new File([new Uint8Array([0x89, 0x50])], 'logo.png', { type: 'image/png' });
        Object.defineProperty(input, 'files', { value: [file], configurable: true });

        input.dispatchEvent(new Event('change'));
        await settle();
        fixture.detectChanges();

        expect(api.setBrandingPicture).toHaveBeenCalledWith('logo', file);
        expect(element().querySelector<HTMLImageElement>('[data-picture="logo"] img')!.getAttribute('src')).toBe(logo);

        api.setBrandingPicture.mockRejectedValueOnce(
            new ApiError(400, 'refused', { logo: ["SVG pictures aren't accepted, as they can hold scripts."] }),
        );
        input.dispatchEvent(new Event('change'));
        await settle();
        fixture.detectChanges();
        expect(text()).toContain("SVG pictures aren't accepted");
    });

    it('removes a picture', async () => {
        api.branding.mockResolvedValue({ ...NONE, background: 'api/v1/branding/background?v=3' });
        await create();
        api.removeBrandingPicture.mockResolvedValue(NONE);

        buttonNamed(element().querySelector('[data-picture="background"]')!, 'Remove')!.click();
        await settle();
        fixture.detectChanges();

        expect(api.removeBrandingPicture).toHaveBeenCalledWith('background');
        expect(element().querySelector('[data-picture="background"] img')).toBeNull();
    });
});
