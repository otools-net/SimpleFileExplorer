import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Api } from '../core/api/api.service';
import { mockApi, type ApiMock } from '../../testing/fakes';
import type { SessionInfo } from '../core/models/access.models';
import { LoginPageComponent } from './login-page.component';

describe('Sign-in page with single sign-on', () => {
    let api: ApiMock;

    const VISITOR: SessionInfo = {
        user: null,
        tenant: null,
        tenants: [],
        guestTenants: [],
        setupRequired: false,
        setupAvailable: false,
        canBrowse: false,
    };

    function configure(query: Record<string, string>): void {
        api = mockApi();
        TestBed.configureTestingModule({
            providers: [
                provideRouter([]),
                { provide: Api, useValue: api },
                { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(query) } } },
            ],
        });
    }

    afterEach(() => TestBed.resetTestingModule());

    async function render(session: SessionInfo): Promise<HTMLElement> {
        api.session.mockResolvedValue(session);
        const fixture = TestBed.createComponent(LoginPageComponent);
        fixture.detectChanges();
        for (let i = 0; i < 2; i++) {
            await fixture.whenStable();
            fixture.detectChanges();
        }
        return fixture.nativeElement as HTMLElement;
    }

    it("offers the provider's button beside the password form, named after the provider", async () => {
        configure({});
        const element = await render({ ...VISITOR, singleSignOn: 'Authentik' });

        expect(element.querySelector('[data-single-sign-on]')!.textContent!.trim()).toBe('Sign in with Authentik');
        expect(element.querySelector('#login-password')).not.toBeNull();
    });

    it('offers no button when single sign-on is off, and a generic one without a name', async () => {
        configure({});
        expect((await render(VISITOR)).querySelector('[data-single-sign-on]')).toBeNull();
        TestBed.resetTestingModule();
        configure({});
        const generic = await render({ ...VISITOR, singleSignOn: '' });
        expect(generic.querySelector('[data-single-sign-on]')!.textContent!.trim()).toBe('Sign in with single sign-on');
    });

    it("tells why the provider's sign-in failed when the server sends the page back", async () => {
        configure({ sso: 'disabled' });
        const element = await render({ ...VISITOR, singleSignOn: 'Authentik' });

        expect(element.querySelector('[role=alert]')!.textContent).toContain('This account is disabled.');
    });
});
