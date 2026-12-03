import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ApiMock, mockApi, settle, testProviders } from '../../testing/fakes';
import { ProviderSetup } from '../core/models/connection.models';
import { MultiSelectField, MultiSelectFieldComponent } from './multi-select-field.component';

const KINDS: MultiSelectField = {
    key: 'connections.providers',
    label: 'Kinds allowed',
    hint: '',
    type: 'multi-select',
    options: 'connectionKinds',
    all: 'All kinds',
};

const LEVELS: MultiSelectField = {
    key: 'connections.levels',
    label: 'Levels allowed',
    hint: '',
    type: 'multi-select',
    options: [
        ['account', 'Only me'],
        ['library', 'This space'],
        ['server', 'The server'],
    ],
};

function kind(kind: string, name: string): ProviderSetup {
    return {
        kind,
        name,
        icon: 'globe',
        offered: true,
        allowed: true,
        fields: [],
        returnAddress: '',
        appSecret: null,
        appSecretRequired: false,
    };
}

@Component({
    imports: [MultiSelectFieldComponent],
    template: `<sfe-multi-select-field
        [field]="field()"
        id="f"
        [value]="value()"
        [disabled]="disabled()"
        (changed)="value.set($event)"
    />`,
})
class Host {
    readonly field = signal(KINDS);
    readonly value = signal('');
    readonly disabled = signal(false);
}

describe('MultiSelectFieldComponent', () => {
    let api: ApiMock;

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        api.connectionProviders.mockResolvedValue([kind('dropbox', 'Dropbox'), kind('fake', 'Fake')]);
    });

    afterEach(() => TestBed.resetTestingModule());

    async function open(field: MultiSelectField, value: string) {
        const fixture = TestBed.createComponent(Host);
        fixture.componentInstance.field.set(field);
        fixture.componentInstance.value.set(value);
        await settle();
        fixture.detectChanges();
        const el = fixture.nativeElement as HTMLElement;
        const boxes = () =>
            [...el.querySelectorAll('label')].map((label) => ({
                text: label.textContent!.trim().replace(/\s+/g, ' '),
                input: label.querySelector('input')!,
            }));
        const click = async (text: string) => {
            boxes()
                .find((box) => box.text.startsWith(text))!
                .input.click();
            await settle();
            fixture.detectChanges();
        };
        return { fixture, el, boxes, click, host: fixture.componentInstance };
    }

    it('lists the kinds this server knows, with All ticked when none is picked', async () => {
        const { boxes } = await open(KINDS, '');

        expect(boxes().map((box) => [box.text, box.input.checked])).toEqual([
            ['All kinds', true],
            ['Dropbox', false],
            ['Fake', false],
        ]);
        expect(boxes()[0].input.id).toBe('f');
    });

    it('picks kinds, and All unticks them', async () => {
        const { click, boxes, host } = await open(KINDS, '');

        await click('Fake');
        await click('Dropbox');
        expect(host.value()).toBe('fake\ndropbox');
        expect(boxes()[0].input.checked).toBe(false);

        await click('Dropbox');
        expect(host.value()).toBe('fake');

        await click('All kinds');
        expect(host.value()).toBe('');
        // All can't be unticked by itself.
        await click('All kinds');
        expect(boxes()[0].input.checked).toBe(true);
        expect(host.value()).toBe('');
    });

    it('shows a saved kind the server does not know flagged, kept until unticked', async () => {
        const { click, boxes, host } = await open(KINDS, 'Gone\ndropbox');

        expect(boxes().map((box) => [box.text, box.input.checked])).toEqual([
            ['All kinds', false],
            ['Dropbox', true],
            ['Fake', false],
            ['goneNot known to this server', true],
        ]);

        await click('Fake');
        expect(host.value()).toBe('gone\ndropbox\nfake');
        await click('gone');
        expect(host.value()).toBe('dropbox\nfake');
        expect(boxes().some((box) => box.text.startsWith('gone'))).toBe(false);
    });

    it('shows the saved kinds as they are when the kinds cannot be listed', async () => {
        api.connectionProviders.mockRejectedValue(new Error('down'));
        const { el, boxes } = await open(KINDS, 'dropbox');

        expect(boxes().map((box) => [box.text, box.input.checked])).toEqual([
            ['All kinds', false],
            ['dropbox', true],
        ]);
        expect(el.querySelector('.field-error')!.textContent).toContain('Could not list');
    });

    it('offers fixed options without asking the server, nothing ticked meaning none', async () => {
        const { boxes, click, host } = await open(LEVELS, 'account\nserver');

        expect(api.connectionProviders).not.toHaveBeenCalled();
        expect(boxes().map((box) => [box.text, box.input.checked])).toEqual([
            ['Only me', true],
            ['This space', false],
            ['The server', true],
        ]);
        await click('Only me');
        await click('The server');
        expect(host.value()).toBe('');
    });

    it('greys every box when the setting is locked', async () => {
        const { fixture, boxes } = await open(LEVELS, 'account');
        fixture.componentInstance.disabled.set(true);
        fixture.detectChanges();

        expect(boxes().every((box) => box.input.disabled)).toBe(true);
    });
});
