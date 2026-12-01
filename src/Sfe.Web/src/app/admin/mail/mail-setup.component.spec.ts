import { Component, computed, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiMock, buttonNamed, mockApi, settle, testProviders, type } from '../../../testing/fakes';
import { SettingsForm } from '../../settings/settings-form.service';
import type { MailStatus } from '../admin.models';
import { MailSetupComponent } from './mail-setup.component';

describe('E-mail setup', () => {
    @Component({ imports: [MailSetupComponent], template: `<sfe-mail-setup />` })
    class Host {}

    /** The settings form as far as the component looks: loaded, and whether something is unsaved. */
    class FormStub {
        readonly loaded = signal(true);
        readonly unsaved = signal(false);
        readonly changed = computed(() => this.unsaved());
    }

    let api: ApiMock;
    let form: FormStub;
    let fixture: ComponentFixture<Host>;
    const element = () => fixture.nativeElement as HTMLElement;
    const text = () => element().textContent!.replace(/\s+/g, ' ').trim();

    const SMTP: MailStatus = { transport: 'smtp', problem: null, password: 'none', folder: null };

    async function create(status: MailStatus): Promise<void> {
        api.mailStatus.mockResolvedValue(status);
        fixture = TestBed.createComponent(Host);
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
    }

    async function refresh(): Promise<void> {
        await settle();
        fixture.detectChanges();
    }

    beforeEach(() => {
        api = mockApi();
        form = new FormStub();
        TestBed.configureTestingModule({
            providers: [...testProviders(api), { provide: SettingsForm, useValue: form }],
        });
    });

    afterEach(() => TestBed.resetTestingModule());

    it('says what is missing for mail to go', async () => {
        await create({ ...SMTP, problem: 'No SMTP server is set for e-mail.' });

        expect(element().querySelector('[data-mail-state]')!.textContent).toContain(
            'No e-mail can be sent: No SMTP server is set for e-mail.',
        );
    });

    it('sends the password typed, forgets it, and reads where it comes from again', async () => {
        await create(SMTP);
        api.setMailPassword.mockResolvedValue(undefined);
        api.mailStatus.mockResolvedValue({ ...SMTP, password: 'page' });

        type(element().querySelector<HTMLInputElement>('[data-mail-password]')!, 'app password');
        await refresh();
        buttonNamed(element(), 'Save password')!.click();
        await refresh();

        expect(api.setMailPassword).toHaveBeenCalledWith('app password');
        expect(element().querySelector<HTMLInputElement>('[data-mail-password]')!.value).toBe('');
        expect(text()).toContain('Set, and never shown again');
        expect(buttonNamed(element(), 'Remove password')).toBeDefined();
    });

    it("shows the SMTP server's answer when the test fails", async () => {
        await create(SMTP);
        api.testMail.mockResolvedValue({ sent: false, error: 'The SMTP server answered 535: bad credentials' });

        type(element().querySelector<HTMLInputElement>('[data-test-to]')!, ' ann@example.com ');
        await refresh();
        buttonNamed(element(), 'Send a test message')!.click();
        await refresh();

        expect(api.testMail).toHaveBeenCalledWith('ann@example.com');
        expect(element().querySelector('[data-test-result]')!.textContent).toBe(
            'The SMTP server answered 535: bad credentials',
        );
    });

    it('offers no test while mail is off', async () => {
        await create({ ...SMTP, transport: 'none' });

        type(element().querySelector<HTMLInputElement>('[data-test-to]')!, 'ann@example.com');
        await refresh();

        expect(text()).toContain('E-mail is off');
        expect(buttonNamed(element(), 'Send a test message')!.disabled).toBe(true);
    });

    it('reads the status again once the settings are saved', async () => {
        await create(SMTP);
        form.unsaved.set(true);
        await refresh();
        api.mailStatus.mockResolvedValue({ ...SMTP, transport: 'folder', folder: '/data/mail' });

        form.unsaved.set(false);
        await refresh();

        expect(text()).toContain('Each message is written to a file in /data/mail.');
    });
});
