import { Component, computed, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiMock, mockApi, settle, testProviders } from '../../../testing/fakes';
import { SettingsForm } from '../../settings/settings-form.service';
import type { ProxySignInStatus } from '../admin.models';
import { ProxySignInSetupComponent } from './proxy-sign-in-setup.component';

describe('Proxy sign-in setup', () => {
    @Component({ imports: [ProxySignInSetupComponent], template: `<sfe-proxy-sign-in-setup />` })
    class Host {}

    /** The settings form as far as the component looks: loaded, and whether something is unsaved. */
    class FormStub {
        readonly loaded = signal(true);
        readonly changed = computed(() => false);
    }

    let api: ApiMock;
    let fixture: ComponentFixture<Host>;
    const element = () => fixture.nativeElement as HTMLElement;
    const textOf = (selector: string) => element().querySelector(selector)!.textContent!.replace(/\s+/g, ' ').trim();

    const THROUGH_PROXY: ProxySignInStatus = {
        on: true,
        problem: null,
        trustedProxies: ['192.0.2.10', '10.0.0.0/8'],
        broad: ['10.0.0.0/8'],
        peer: '192.0.2.10',
        peerTrusted: true,
        person: { name: 'bob', email: null, displayName: 'Bob', groups: ['family', 'work'] },
    };

    async function create(status: ProxySignInStatus): Promise<void> {
        api = mockApi();
        api.proxySignInStatus.mockResolvedValue(status);
        TestBed.configureTestingModule({
            providers: [...testProviders(api), { provide: SettingsForm, useValue: new FormStub() }],
        });
        fixture = TestBed.createComponent(Host);
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
    }

    afterEach(() => TestBed.resetTestingModule());

    it('tells what the proxy sent with this request, and warns of whole networks', async () => {
        await create(THROUGH_PROXY);

        expect(textOf('[data-proxy-state]')).toContain("trusted proxy's header signs people in");
        expect(textOf('[data-trusted-proxies]')).toBe('192.0.2.10, 10.0.0.0/8');
        expect(textOf('[data-broad]')).toContain('10.0.0.0/8');
        expect(textOf('[data-person]')).toContain('The proxy named bob.');
        expect(textOf('[data-person]')).toContain('Groups: family, work.');
    });

    it('says what is missing, and that a request from elsewhere shows nothing', async () => {
        await create({
            ...THROUGH_PROXY,
            on: false,
            problem: 'Proxy sign-in is off.',
            trustedProxies: [],
            broad: [],
            peer: '198.51.100.1',
            peerTrusted: false,
            person: null,
        });

        expect(textOf('[data-proxy-state]')).toContain('Proxy sign-in is off.');
        expect(textOf('[data-trusted-proxies]')).toContain('No proxy is named');
        expect(textOf('[data-this-request]')).toContain('198.51.100.1, which is not a trusted proxy');
        expect(element().querySelector('[data-person]')).toBeNull();
    });
});
