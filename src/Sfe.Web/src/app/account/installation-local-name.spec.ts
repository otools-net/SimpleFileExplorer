import { Component, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ApiMock, installationView, mockApi, settle, testProviders } from '../../testing/fakes';
import { InstallationView, LocalNameState } from '../core/models/access.models';
import { InstallationFormComponent } from './installation-form.component';
import { localNameNote } from './local-name-texts';

const UNSET = { value: null, locked: false, lockedBy: null };
const EXTERNAL = { value: 'External', locked: false, lockedBy: null };

/** An External server listening on the network, with the name off unless `state` and `enabled` say otherwise. */
function externalView(state: LocalNameState = 'off', enabled: string | null = null): InstallationView {
    return installationView({
        mode: EXTERNAL,
        modeInEffect: 'external',
        network: true,
        port: 5080,
        localName: { enabled: { ...UNSET, value: enabled }, name: UNSET, state },
    });
}

describe('InstallationFormComponent: name on the network', () => {
    @Component({
        imports: [InstallationFormComponent],
        template: `<sfe-installation-form token="the-token" [initial]="view" [setup]="setup" />`,
    })
    class Host {
        view = externalView();
        setup = false;
        readonly form = viewChild.required(InstallationFormComponent);
    }

    let api: ApiMock;

    async function create(
        view: InstallationView,
        setup = false,
    ): Promise<{ element: HTMLElement; form: InstallationFormComponent }> {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        const fixture = TestBed.createComponent(Host);
        fixture.componentInstance.view = view;
        fixture.componentInstance.setup = setup;
        await settle();
        return { element: fixture.nativeElement, form: fixture.componentInstance.form() };
    }

    afterEach(() => vi.restoreAllMocks());

    it('is offered on an External server that the network may open, and sends the name once ticked', async () => {
        const { element, form } = await create(externalView());
        api.saveInstallation.mockResolvedValue({ settings: externalView(), restartRequired: true });

        expect(element.querySelector('#installation-local-name')).toBeNull();
        element.querySelector<HTMLInputElement>('#installation-announce-name')!.click();
        await settle();
        const name = element.querySelector<HTMLInputElement>('#installation-local-name')!;
        name.value = ' Photos ';
        name.dispatchEvent(new Event('input'));
        await settle();
        await form.save();

        expect(element.textContent).toContain('http://photos.local:5080');
        expect(api.saveInstallation).toHaveBeenCalledWith('the-token', { announceName: true, localName: 'Photos' });
    });

    it('is not offered on a Local server, a server for this computer only, or during the setup', async () => {
        const local = installationView({ localName: externalView().localName });
        const thisComputer = { ...externalView(), network: false };

        for (const [view, setup] of [
            [local, false],
            [thisComputer, false],
            [externalView(), true],
        ] as const) {
            const { element } = await create(view, setup);
            expect(element.querySelector('#installation-announce-name')).toBeNull();
            TestBed.resetTestingModule();
        }
    });

    it('says what the announcer does since the start', async () => {
        const { element } = await create(externalView('conflict', 'True'));

        expect(element.querySelector('.installation-local-name-state')!.textContent).toContain(
            'Another device on your network already uses this name',
        );
        expect(element.querySelector<HTMLInputElement>('#installation-announce-name')!.checked).toBe(true);
    });

    it('has a sentence for every state but off and starting', () => {
        const states: LocalNameState[] = [
            'invalidName',
            'container',
            'localMode',
            'noLocalNetwork',
            'announced',
            'conflict',
            'failed',
        ];

        for (const state of states) expect(localNameNote(state, 'http://sfe.local:5080')).toBeTruthy();
        expect(localNameNote('announced', 'http://sfe.local:5080')).toContain('http://sfe.local:5080');
        expect(localNameNote('off', 'http://sfe.local:5080')).toBeNull();
        expect(localNameNote('starting', 'http://sfe.local:5080')).toBeNull();
    });
});
