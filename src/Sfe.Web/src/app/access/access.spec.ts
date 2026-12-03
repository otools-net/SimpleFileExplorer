import { TestBed } from '@angular/core/testing';
import { AccountSectionComponent } from '../account/account-section.component';
import { SessionInfo } from '../core/models/access.models';
import { HelpComponent } from '../shared/help.component';
import { ApiMock, buttonNamed, loadConfig, mockApi, settingsValues, settle, testProviders } from '../../testing/fakes';

let api: ApiMock;
let element: HTMLElement;

function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
}

beforeEach(() => (api = mockApi()));
afterEach(() => vi.restoreAllMocks());

describe('HelpComponent', () => {
    it('opens and closes its explanation under the button', async () => {
        TestBed.configureTestingModule({ providers: testProviders(api) });
        const fixture = TestBed.createComponent(HelpComponent);
        fixture.componentRef.setInput('about', 'Groups');
        element = fixture.nativeElement;
        await settle();
        const button = element.querySelector<HTMLButtonElement>('.help-button')!;

        expect(button.getAttribute('aria-expanded')).toBe('false');
        expect(button.title).toContain('Groups');
        expect(element.querySelector('.help-panel')).toBeNull();

        button.click();
        await settle();
        expect(button.getAttribute('aria-expanded')).toBe('true');
        expect(element.querySelector('.help-panel')!.id).toBe(button.getAttribute('aria-controls'));

        buttonNamed(element, 'Got it')!.click();
        await settle();
        expect(element.querySelector('.help-panel')).toBeNull();
    });
});

describe('AccountSectionComponent', () => {
    it('changes the password of the signed-in account', async () => {
        api.changePassword.mockResolvedValue({} as SessionInfo);
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
        const fixture = TestBed.createComponent(AccountSectionComponent);
        fixture.componentRef.setInput('tab', 'password');
        element = fixture.nativeElement;
        await settle();

        type('#password-current', 'old-password');
        type('#password-new', 'new-password');
        type('#password-confirm', 'new-password');
        await settle();
        buttonNamed(element, 'Change the password')!.click();
        await settle();

        expect(api.changePassword).toHaveBeenCalledWith('old-password', 'new-password');
        expect(element.querySelector<HTMLInputElement>('#password-current')!.value).toBe('');
    });

    it('shows the second step at sign-in on its own page, not under the password', async () => {
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
        const fixture = TestBed.createComponent(AccountSectionComponent);
        fixture.componentRef.setInput('tab', 'password');
        element = fixture.nativeElement;
        await settle();
        expect(element.querySelector('sfe-second-step')).toBeNull();

        fixture.componentRef.setInput('tab', 'second-step');
        await settle();
        expect(element.querySelector('sfe-second-step')).not.toBeNull();
        expect(element.querySelector('#password-current')).toBeNull();
    });

    it('edits only the preferences users set for themselves', async () => {
        api.preferences.mockResolvedValue({
            values: settingsValues(),
            customized: false,
            level: 'user',
            keys: {
                'player.seekSeconds': {
                    scope: 'user',
                    source: 'server',
                    editable: true,
                    lockable: false,
                    locked: false,
                    lockedBy: null,
                    inherited: 10,
                },
                'player.loop': {
                    scope: 'user',
                    source: 'tenant',
                    editable: false,
                    lockable: false,
                    locked: false,
                    lockedBy: 'tenant',
                    inherited: false,
                },
                'scan.computeHashes': {
                    scope: 'tenant',
                    source: 'environment',
                    editable: false,
                    lockable: false,
                    locked: false,
                    lockedBy: null,
                    inherited: true,
                },
            },
        });
        api.savePreferenceChanges.mockResolvedValue({
            values: settingsValues(),
            customized: true,
            level: 'user',
            keys: null,
        });
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
        const fixture = TestBed.createComponent(AccountSectionComponent);
        fixture.componentRef.setInput('tab', 'preferences');
        element = fixture.nativeElement;
        await settle();

        const seek = element.querySelector<HTMLInputElement>('#setting-player-seekSeconds')!;
        expect(seek.closest<HTMLElement>('.field')!.hidden).toBe(false);
        expect(element.querySelector<HTMLInputElement>('#setting-player-loop')!.disabled).toBe(true);
        expect(element.querySelector('#setting-player-loop')!.closest('.setting-check')!.textContent).toContain(
            'Locked by the space',
        );
        expect(element.querySelector('#setting-scan-computeHashes')).toBeNull();

        seek.value = '30';
        seek.dispatchEvent(new Event('input'));
        await settle();
        buttonNamed(element, 'Save')!.click();
        await settle();

        expect(api.savePreferenceChanges).toHaveBeenCalledWith({ values: { 'player.seekSeconds': 30 } });
    });
});
