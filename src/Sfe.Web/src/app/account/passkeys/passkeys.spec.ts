import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Api } from '../../core/api/api.service';
import { mockApi, type ApiMock } from '../../../testing/fakes';
import type { SessionInfo } from '../../core/models/access.models';
import { LoginPageComponent } from '../login-page.component';
import { PasskeysComponent } from './passkeys.component';
import { bytes, passkeyBrowserError, text } from './webauthn';

describe('Passkeys', () => {
    let api: ApiMock;
    const credentials = { get: vi.fn(), create: vi.fn() };

    const VISITOR: SessionInfo = {
        user: null,
        tenant: null,
        tenants: [],
        guestTenants: [],
        setupRequired: false,
        setupAvailable: false,
        canBrowse: false,
    };

    beforeEach(() => {
        api = mockApi();
        // jsdom has no WebAuthn: a secure page with a browser that has it, its authenticator mocked.
        Object.defineProperty(window, 'isSecureContext', { value: true, configurable: true });
        Object.defineProperty(window, 'PublicKeyCredential', { value: function () {}, configurable: true });
        Object.defineProperty(navigator, 'credentials', { value: credentials, configurable: true });
        credentials.get.mockReset();
        credentials.create.mockReset();
        TestBed.configureTestingModule({
            providers: [
                provideRouter([]),
                { provide: Api, useValue: api },
                { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({}) } } },
            ],
        });
    });

    afterEach(() => TestBed.resetTestingModule());

    async function render<T>(component: Type<T>): Promise<HTMLElement> {
        const fixture = TestBed.createComponent(component);
        fixture.detectChanges();
        for (let i = 0; i < 3; i++) {
            await fixture.whenStable();
            fixture.detectChanges();
        }
        return fixture.nativeElement as HTMLElement;
    }

    /** What a browser's `navigator.credentials.get()` gives back. */
    function assertion(): unknown {
        const buffer = (values: number[]) => new Uint8Array(values).buffer;
        return {
            id: 'AQID',
            rawId: buffer([1, 2, 3]),
            response: {
                clientDataJSON: buffer([123, 125]),
                authenticatorData: buffer([9]),
                signature: buffer([8]),
                userHandle: buffer([7]),
            },
        };
    }

    it('writes bytes as base64url and reads them back', () => {
        const all = new Uint8Array(Array.from({ length: 256 }, (_, i) => i));
        const written = text(all.buffer);

        expect(written).not.toMatch(/[+/=]/);
        expect(new Uint8Array(bytes(written))).toEqual(all);
    });

    it("tells a cancelled request apart from the server's refusals", () => {
        expect(passkeyBrowserError(new DOMException('no', 'NotAllowedError'))).toContain('cancelled');
        expect(passkeyBrowserError(new Error('Wrong'))).toBeNull();
    });

    it('signs in with a passkey from the sign-in page', async () => {
        api.session.mockResolvedValue({ ...VISITOR, passkeys: true });
        api.passkeySignIn.mockResolvedValue({
            challenge: 'AAEC',
            rpId: 'files.example.com',
            timeout: 300000,
            allowCredentials: [],
            userVerification: 'required',
        });
        api.signInWithPasskey.mockResolvedValue({ ...VISITOR, canBrowse: true });
        credentials.get.mockResolvedValue(assertion());
        const element = await render(LoginPageComponent);

        (element.querySelector('[data-passkey-sign-in]') as HTMLButtonElement).click();
        await vi.waitFor(() => expect(api.signInWithPasskey).toHaveBeenCalled());

        const asked = credentials.get.mock.calls[0][0].publicKey;
        expect(new Uint8Array(asked.challenge)).toEqual(new Uint8Array([0, 1, 2]));
        expect(asked.userVerification).toBe('required');
        const [sent, remember] = api.signInWithPasskey.mock.calls[0];
        expect(sent.response.userHandle).toBe('Bw');
        expect(remember).toBe(false);
    });

    it('offers no passkey button when no account has one', async () => {
        api.session.mockResolvedValue(VISITOR);
        const element = await render(LoginPageComponent);

        expect(element.querySelector('[data-passkey-sign-in]')).toBeNull();
    });

    it('asks for a passkey, and no code, after the password of an account with passkeys only', async () => {
        api.session.mockResolvedValue(VISITOR);
        api.signIn.mockResolvedValue({
            ...VISITOR,
            secondStep: 'ticket',
            secondStepPasskey: true,
            secondStepCode: false,
        });
        const fixture = TestBed.createComponent(LoginPageComponent);
        fixture.detectChanges();
        await fixture.whenStable();
        fixture.detectChanges();
        const element = fixture.nativeElement as HTMLElement;
        const type = (selector: string, value: string) => {
            const input = element.querySelector(selector) as HTMLInputElement;
            input.value = value;
            input.dispatchEvent(new Event('input'));
        };
        type('#login-name', 'sam');
        type('#login-password', 'sam-password');
        fixture.detectChanges();

        (element.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
        await vi.waitFor(() => expect(api.signIn).toHaveBeenCalled());
        await fixture.whenStable();
        fixture.detectChanges();

        expect(element.querySelector('[data-passkey-second-step]')).not.toBeNull();
        expect(element.querySelector('#login-code')).toBeNull();
    });

    it("lists the account's passkeys and says where they work when this address isn't it", async () => {
        api.ownPasskeys.mockResolvedValue({
            passkeys: [{ id: 1, name: 'Phone', created: '2026-12-01T10:00:00Z', lastUsed: null }],
            problem: null,
            origin: 'https://example.com/',
            code: false,
        });
        const element = await render(PasskeysComponent);

        expect(element.querySelector('[data-passkey]')!.textContent).toContain('Phone');
        expect(element.querySelector('[data-passkeys-unavailable]')!.textContent).toContain(
            'https://example.com/',
        );
        expect(element.querySelector('#passkey-password')).toBeNull();
    });
});
