import { Component, computed, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiMock, buttonNamed, mockApi, settle, testProviders, type } from '../../../testing/fakes';
import { SettingsForm } from '../../settings/settings-form.service';
import type { SingleSignOnStatus } from '../admin.models';
import { SingleSignOnSetupComponent } from './single-sign-on-setup.component';
import { singleSignOnError } from '../../account/login-page.component';

describe('Single sign-on setup', () => {
    @Component({ imports: [SingleSignOnSetupComponent], template: `<sfe-single-sign-on-setup />` })
    class Host {}

    /** The settings form as far as the component looks: loaded, and whether something is unsaved. */
    class FormStub {
        readonly loaded = signal(true);
        readonly unsaved = signal(false);
        readonly changed = computed(() => this.unsaved());
    }

    let api: ApiMock;
    let fixture: ComponentFixture<Host>;
    const element = () => fixture.nativeElement as HTMLElement;
    const text = () => element().textContent!.replace(/\s+/g, ' ').trim();

    const READY: SingleSignOnStatus = {
        on: true,
        problem: null,
        secret: 'none',
        redirectUri: 'https://example.com/api/session/sso/callback',
        privateAddresses: false,
    };

    async function create(status: SingleSignOnStatus): Promise<void> {
        api.singleSignOnStatus.mockResolvedValue(status);
        fixture = TestBed.createComponent(Host);
        fixture.detectChanges();
        await refresh();
    }

    async function refresh(): Promise<void> {
        await settle();
        fixture.detectChanges();
    }

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({
            providers: [...testProviders(api), { provide: SettingsForm, useValue: new FormStub() }],
        });
    });

    afterEach(() => TestBed.resetTestingModule());

    it('shows the address to register, or says what is missing', async () => {
        await create(READY);
        expect(element().querySelector('[data-redirect-uri]')!.textContent).toBe(READY.redirectUri);
        expect(element().querySelector('[data-sso-state]')!.textContent).toContain('offers single sign-on');

        TestBed.resetTestingModule();
        api = mockApi();
        TestBed.configureTestingModule({
            providers: [...testProviders(api), { provide: SettingsForm, useValue: new FormStub() }],
        });
        await create({ ...READY, on: false, problem: 'Single sign-on is off.', redirectUri: null });

        expect(text()).toContain('Nobody can sign in with the provider: Single sign-on is off.');
        expect(text()).toContain("Set the server's public address first");
    });

    it('sends the secret typed, forgets it, and reads where it comes from again', async () => {
        await create(READY);
        api.setSingleSignOnSecret.mockResolvedValue(undefined);
        api.singleSignOnStatus.mockResolvedValue({ ...READY, secret: 'page' });

        type(element().querySelector<HTMLInputElement>('[data-sso-secret]')!, 'client secret');
        await refresh();
        buttonNamed(element(), 'Save secret')!.click();
        await refresh();

        expect(api.setSingleSignOnSecret).toHaveBeenCalledWith('client secret');
        expect(element().querySelector<HTMLInputElement>('[data-sso-secret]')!.value).toBe('');
        expect(text()).toContain('SFE never shows it again');
        expect(buttonNamed(element(), 'Remove secret')).toBeDefined();
    });

    it('lists the checks that passed and the one that failed', async () => {
        await create(READY);
        api.testSingleSignOn.mockResolvedValue({
            ok: false,
            error: "The provider's keys can't be read.",
            passed: ["The provider's discovery document was read."],
        });

        buttonNamed(element(), 'Test the provider')!.click();
        await refresh();

        expect(element().querySelector('[data-test-result]')!.textContent).toContain('discovery document was read');
        expect(element().querySelector('[data-test-error]')!.textContent).toBe("The provider's keys can't be read.");
    });

    it("tells each error of the provider's sign-in on the sign-in page", () => {
        expect(singleSignOnError(null)).toBeNull();
        expect(singleSignOnError('no-account')).toContain('Ask an administrator');
        expect(singleSignOnError('expired')).toContain('Try again');
        expect(singleSignOnError('anything')).toContain('Sign in with your password');
    });
});
