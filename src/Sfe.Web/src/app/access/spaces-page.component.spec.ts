import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { Rights } from '../core/rights';
import {
    ApiMock,
    buttonNamed,
    fakeConfig,
    LIBRARY,
    limitedConfig,
    loadConfig,
    mockApi,
    settle,
    testProviders,
} from '../../testing/fakes';
import { builtIns, catalog, member, space, user, WORK } from '../../testing/access';
import { SpacesPageComponent } from './spaces-page.component';

let api: ApiMock;
let element: HTMLElement;

async function create<T>(component: Type<T>, config = fakeConfig()): Promise<void> {
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, config);
    const fixture = TestBed.createComponent(component);
    element = fixture.nativeElement;
    await settle();
}

function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
}

/** The checkbox of the label whose text contains `text`, among `selector`. */
function checkbox(selector: string, text: string, root: ParentNode = element): HTMLInputElement {
    return [...root.querySelectorAll<HTMLLabelElement>(selector)]
        .find((label) => label.textContent!.includes(text))!
        .querySelector('input')!;
}

beforeEach(() => (api = mockApi()));
afterEach(() => vi.restoreAllMocks());

describe('SpacesPageComponent', () => {
    const library = builtIns(LIBRARY.id, 10);
    const work = builtIns(WORK.id, 20);
    const anna = user(2, 'anna', { groups: [member(library[0]), member(work[1])] });
    const tom = user(3, 'tom', { groups: [member(work[1])] });
    const dave = user(5, 'dave', { groups: [member(library[1])] });

    function serverSpaces(): void {
        api.tenants.mockResolvedValue([
            space(LIBRARY.id, 'Library', { members: 1, groups: 1 }),
            space(WORK.id, 'Work', { members: 2, groups: 4, guestAccess: true }),
        ]);
        api.users.mockResolvedValue([anna, tom, dave]);
        api.rights.mockResolvedValue(catalog);
        api.tenantAccess.mockResolvedValue({
            id: LIBRARY.id,
            name: 'Library',
            guestAccess: false,
            anonymousGuestsAllowed: true,
            disabledRights: [],
        });
    }

    async function openSpace(name: string): Promise<void> {
        [...element.querySelectorAll<HTMLButtonElement>('.space-card')]
            .find((card) => card.textContent!.includes(name))!
            .click();
        await settle();
        await settle();
    }

    it('shows what a space holds and every space as a card', async () => {
        serverSpaces();
        await create(SpacesPageComponent);

        expect(element.querySelector('.access-model')!.textContent).toContain('A library');
        const cards = [...element.querySelectorAll<HTMLElement>('.space-card')];
        expect(cards.map((card) => card.querySelector('strong')!.textContent)).toEqual(['Library', 'Work']);
        expect(cards[0].textContent).toContain('You are here');
        expect(cards[0].textContent).toContain('D:\\Media\\Library');
        expect(cards[0].textContent).toMatch(/1 group/);
        expect(cards[0].textContent).toMatch(/1 account/);
        expect(cards[1].textContent).toContain('4 groups');
        expect(cards[1].textContent).toContain('2 accounts');
        expect(cards[1].textContent).toContain('Visitors let in');
    });

    it('opens another space: its library, and links to its groups, accounts, folder rules and visitors', async () => {
        serverSpaces();
        await create(SpacesPageComponent);

        await openSpace('Work');

        expect(TestBed.inject(Router).url).toContain(`space=${WORK.id}`);
        expect(element.querySelector('.space-title h3')!.textContent).toBe('Work');
        expect(element.querySelector('.access-library')!.textContent).toContain('D:\\Media\\Work');
        const links = [...element.querySelectorAll<HTMLAnchorElement>('.space-detail a.space-card')];
        expect(links.map((link) => link.querySelector('strong')!.textContent)).toEqual([
            'Groups',
            'Accounts',
            'Folder access',
            'Visitors',
        ]);
        expect(links.map((link) => new URL(link.href).search)).toEqual(
            ['groups', 'accounts', 'folders', 'visitors'].map((page) => `?section=access&page=${page}&space=2`),
        );
        expect(links[3].textContent).toContain('Visitors are let in');
        expect(api.groups).not.toHaveBeenCalled();

        buttonNamed(element, 'All spaces')!.click();
        await settle();
        expect(element.querySelectorAll('.space-card')).toHaveLength(2);
    });

    it('switches off at once the rights that change files, or every right that changes something', async () => {
        serverSpaces();
        api.groups.mockResolvedValue(work);
        api.updateTenant.mockResolvedValue(space(WORK.id, 'Work'));
        await create(SpacesPageComponent);
        await openSpace('Work');

        buttonNamed(element, 'Edit space')!.click();
        await settle();
        buttonNamed(element, 'Files read-only')!.click();
        await settle();
        expect(checkbox('.access-choices.rights label', Rights.editImages).checked).toBe(true);
        expect(checkbox('.access-choices.rights label', Rights.manageTags).checked).toBe(false);
        buttonNamed(element.querySelector('sfe-space-editor')!, 'Save')!.click();
        await settle();
        expect(api.updateTenant).toHaveBeenLastCalledWith(
            WORK.id,
            expect.objectContaining({ disabledRights: [Rights.editImages] }),
        );

        buttonNamed(element, 'Edit space')!.click();
        await settle();
        buttonNamed(element, 'Read-only')!.click();
        await settle();
        buttonNamed(element.querySelector('sfe-space-editor')!, 'Save')!.click();
        await settle();
        expect(api.updateTenant).toHaveBeenLastCalledWith(
            WORK.id,
            expect.objectContaining({ disabledRights: [Rights.editImages, Rights.manageTags] }),
        );
    });

    it('creates a space on a folder picked inside the allowed roots, then opens it', async () => {
        serverSpaces();
        api.groups.mockResolvedValue(work);
        api.tenantFolders.mockImplementation(async (path) =>
            path
                ? { path, parent: null, folders: [] }
                : { path: null, parent: null, folders: [{ name: 'D:\\Media', path: 'D:\\Media' }] },
        );
        api.createTenant.mockImplementation(async () => {
            api.tenants.mockResolvedValue([space(LIBRARY.id, 'Library'), space(WORK.id, 'Work')]);
            return space(WORK.id, 'Work');
        });
        api.tenants.mockResolvedValueOnce([space(LIBRARY.id, 'Library')]);
        await create(SpacesPageComponent);

        buttonNamed(element, 'New space')!.click();
        await settle();
        buttonNamed(element, 'D:\\Media')!.click();
        await settle();
        type('#space-name', 'Work');
        await settle();
        buttonNamed(element, 'Create')!.click();
        await settle();
        await settle();

        expect(api.tenantFolders).toHaveBeenCalledWith('D:\\Media');
        expect(api.createTenant).toHaveBeenCalledWith({
            name: 'Work',
            slug: null,
            root: 'D:\\Media',
            guestAccess: false,
            disabled: false,
            disabledRights: [],
        });
        expect(api.config).toHaveBeenCalledTimes(2);
        expect(element.querySelector('.space-title h3')!.textContent).toBe('Work');
    });

    it("shows a space's administrator their own space directly", async () => {
        api.tenantAccess.mockResolvedValue({
            id: LIBRARY.id,
            name: 'Library',
            guestAccess: false,
            anonymousGuestsAllowed: false,
            disabledRights: [],
        });
        await create(SpacesPageComponent, limitedConfig([Rights.browse, Rights.manageMembers]));
        await settle();

        expect(api.tenants).not.toHaveBeenCalled();
        expect(element.querySelector('.space-title h3')!.textContent).toBe('Library');
        expect(buttonNamed(element, 'All spaces')).toBeUndefined();
        expect(buttonNamed(element, 'Edit space')).toBeUndefined();
        const visitors = [...element.querySelectorAll<HTMLElement>('a.space-card')][3];
        expect(visitors.textContent).toContain("Only the space's accounts may open it.");
    });
});
