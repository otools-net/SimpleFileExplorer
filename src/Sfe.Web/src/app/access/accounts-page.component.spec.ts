import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ApiError } from '../core/api/api.service';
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
import { builtIns, member, space, user, WORK } from '../../testing/access';
import { AccountsPageComponent } from './accounts-page.component';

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

function choose(selector: string, value: string): void {
    const select = element.querySelector<HTMLSelectElement>(selector)!;
    select.value = value;
    select.dispatchEvent(new Event('change'));
}

/** The checkbox of the label whose text contains `text`, among `selector`. */
function checkbox(selector: string, text: string, root: ParentNode = element): HTMLInputElement {
    return [...root.querySelectorAll<HTMLLabelElement>(selector)]
        .find((label) => label.textContent!.includes(text))!
        .querySelector('input')!;
}

beforeEach(() => (api = mockApi()));
afterEach(() => vi.restoreAllMocks());

describe('AccountsPageComponent', () => {
    const library = builtIns(LIBRARY.id, 10);
    const work = builtIns(WORK.id, 20);

    it('lists every account with its spaces and its groups in each', async () => {
        api.users.mockResolvedValue([
            user(1, 'admin', { isServerAdmin: true }),
            user(2, 'anna', { displayName: 'Anna', groups: [member(library[0]), member(work[1])] }),
            user(3, 'kids', { kind: 'guest', disabled: true, lockedOut: true }),
        ]);
        api.groups.mockResolvedValue([...library, ...work]);
        api.tenants.mockResolvedValue([space(LIBRARY.id, 'Library'), space(WORK.id, 'Work')]);
        await create(AccountsPageComponent);

        const rows = [...element.querySelectorAll<HTMLElement>('.access-row')];
        expect(api.users).toHaveBeenCalledWith(true);
        expect(api.groups).toHaveBeenCalledWith(true);
        expect(rows.map((row) => row.querySelector('strong')!.textContent)).toEqual(['admin', 'Anna', 'kids']);
        expect(rows[0].textContent).toContain('Server administrator');
        expect(rows[0].textContent).toContain('Opens every space');
        expect(
            [...rows[1].querySelectorAll('.access-memberships li')].map((li) =>
                [...li.querySelectorAll('span')].map((span) => span.textContent!.trim()).join(' '),
            ),
        ).toEqual(['Library Administrators', 'Work Users']);
        expect(rows[2].textContent).toContain('Guest account');
        expect(rows[2].textContent).toContain('Disabled');
        expect(rows[2].textContent).toContain('Locked');
        expect(rows[2].textContent).toContain('In no space');
        expect(buttonNamed(rows[0], 'Delete')).toBeUndefined();
    });

    it('creates an account in several spaces, with its groups in each', async () => {
        api.users.mockResolvedValue([]);
        api.groups.mockResolvedValue([...library, ...work]);
        api.tenants.mockResolvedValue([space(LIBRARY.id, 'Library'), space(WORK.id, 'Work')]);
        api.createUser.mockResolvedValue(user(4, 'bob'));
        await create(AccountsPageComponent);

        buttonNamed(element, 'New account')!.click();
        await settle();
        expect(element.textContent).toContain('In no space yet');
        type('#account-name', ' bob ');
        type('#account-password', 'bob-password');
        type('#account-email', ' bob@example.com ');
        choose('#account-add-space', String(LIBRARY.id));
        await settle();
        choose('#account-add-space', String(WORK.id));
        await settle();
        const spaces = [...element.querySelectorAll<HTMLElement>('.access-space')];
        expect(spaces.map((fieldset) => fieldset.querySelector('.access-space-name')!.textContent)).toEqual([
            'Library',
            'Work',
        ]);
        expect(element.querySelector('#account-add-space')).toBeNull();
        checkbox('.access-chip', 'Administrators', spaces[0]).click();
        checkbox('.access-chip', 'Users', spaces[0]).click();
        await settle();
        buttonNamed(element, 'Create')!.click();
        await settle();

        expect(api.createUser).toHaveBeenCalledWith({
            userName: 'bob',
            displayName: null,
            password: 'bob-password',
            email: 'bob@example.com',
            askPasswordChange: true,
            kind: 'user',
            isServerAdmin: false,
            disabled: false,
            unlock: false,
            groupIds: [21, 10],
        });
        expect(api.users).toHaveBeenCalledTimes(2);
    });

    it('takes an account out of a space with its groups there, keeping the others', async () => {
        const anna = user(2, 'anna', { groups: [member(library[1]), member(work[1])] });
        api.users.mockResolvedValue([anna]);
        api.groups.mockResolvedValue([...library, ...work]);
        api.tenants.mockResolvedValue([space(LIBRARY.id, 'Library'), space(WORK.id, 'Work')]);
        api.updateUser.mockResolvedValue(anna);
        await create(AccountsPageComponent);

        buttonNamed(element, 'Edit')!.click();
        await settle();
        const workSpace = [...element.querySelectorAll<HTMLElement>('.access-space')][1];
        buttonNamed(workSpace, 'Remove from this space')!.click();
        await settle();
        buttonNamed(element, 'Save')!.click();
        await settle();

        expect(api.updateUser).toHaveBeenCalledWith(2, expect.objectContaining({ groupIds: [11] }));
    });

    it("shows an account's address and sends the one typed, or none to remove it", async () => {
        const anna = user(2, 'anna', { email: 'anna@example.com', emailConfirmed: '2026-12-01T00:00:00Z' });
        api.users.mockResolvedValue([anna]);
        api.groups.mockResolvedValue(library);
        api.tenants.mockResolvedValue([space(LIBRARY.id, 'Library')]);
        api.updateUser.mockRejectedValueOnce(new ApiError(400, 'x', { email: ['One e-mail address.'] }));
        api.updateUser.mockResolvedValue(anna);
        await create(AccountsPageComponent);

        buttonNamed(element, 'Edit')!.click();
        await settle();
        expect(element.querySelector<HTMLInputElement>('#account-email')!.value).toBe('anna@example.com');
        type('#account-email', 'not an address');
        buttonNamed(element, 'Save')!.click();
        await settle();
        expect(element.querySelector('.field-error')!.textContent).toContain('One e-mail address');
        type('#account-email', '  ');
        buttonNamed(element, 'Save')!.click();
        await settle();

        expect(api.updateUser).toHaveBeenNthCalledWith(1, 2, expect.objectContaining({ email: 'not an address' }));
        expect(api.updateUser).toHaveBeenLastCalledWith(2, expect.objectContaining({ email: '' }));
    });

    it("asks someone else's account for a new password unless unticked, and says when one is asked", async () => {
        const anna = user(2, 'anna', { passwordChangeAsked: '2026-12-01T00:00:00Z' });
        api.users.mockResolvedValue([anna]);
        api.groups.mockResolvedValue(library);
        api.tenants.mockResolvedValue([space(LIBRARY.id, 'Library')]);
        api.updateUser.mockResolvedValue(anna);
        await create(AccountsPageComponent);

        buttonNamed(element, 'Edit')!.click();
        await settle();
        expect(element.textContent).toContain('must choose a new password at its next sign-in');
        type('#account-password', 'given-password-1');
        await settle();
        const tick = checkbox('label.check', 'Ask for a new password at next sign-in');
        expect(tick.checked).toBe(true);
        tick.click();
        await settle();
        buttonNamed(element, 'Save')!.click();
        await settle();

        expect(api.updateUser).toHaveBeenCalledWith(2, expect.objectContaining({ askPasswordChange: false }));
    });

    it('warns about a space where the account is in no group', async () => {
        api.users.mockResolvedValue([user(2, 'anna', { groups: [member(library[1])] })]);
        api.groups.mockResolvedValue(library);
        api.tenants.mockResolvedValue([space(LIBRARY.id, 'Library')]);
        await create(AccountsPageComponent);

        buttonNamed(element, 'Edit')!.click();
        await settle();
        checkbox('.access-chip', 'Users').click();
        await settle();

        expect(element.querySelector('.access-space')!.classList).toContain('empty');
        expect(element.querySelector('.access-space')!.textContent).toContain("won't see Library");
    });

    it("lets a space's administrator change only the groups here of an account other spaces share", async () => {
        const shared = user(4, 'carol', { groups: [member(library[1]), { tenantId: 9, groupId: 90, group: 'Users' }] });
        api.users.mockResolvedValue([shared]);
        api.groups.mockResolvedValue(library);
        api.updateUser.mockResolvedValue(shared);
        await create(AccountsPageComponent, limitedConfig([Rights.browse, Rights.manageMembers]));

        expect(api.users).toHaveBeenCalledWith(false);
        expect(api.groups).toHaveBeenCalledWith(false);
        expect(api.tenants).not.toHaveBeenCalled();
        expect(element.textContent).toContain('and another space');
        expect(buttonNamed(element, 'Remove')).toBeDefined();
        buttonNamed(element, 'Edit')!.click();
        await settle();

        expect(element.querySelector<HTMLInputElement>('#account-name')!.disabled).toBe(true);
        expect(element.textContent).not.toContain('Server administrator');
        expect(element.querySelector('#account-add-space')).toBeNull();
        expect(element.textContent).toContain('Also in another space, kept as it is');
        checkbox('.access-chip', 'Administrators').click();
        await settle();
        buttonNamed(element, 'Save')!.click();
        await settle();

        expect(api.updateUser).toHaveBeenCalledWith(4, expect.objectContaining({ groupIds: [11, 10] }));
    });

    it('shows the errors by their fields', async () => {
        api.users.mockResolvedValue([]);
        api.groups.mockResolvedValue(library);
        api.tenants.mockResolvedValue([space(LIBRARY.id, 'Library')]);
        api.createUser.mockRejectedValue(
            new ApiError(400, 'x', { userName: ['There is already an account named “bob”.'] }),
        );
        await create(AccountsPageComponent);

        buttonNamed(element, 'New account')!.click();
        await settle();
        buttonNamed(element, 'Create')!.click();
        await settle();

        expect(element.querySelector('.field-error')!.textContent).toContain('already an account');
    });
});
