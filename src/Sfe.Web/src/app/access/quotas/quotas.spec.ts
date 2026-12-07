import { TestBed } from '@angular/core/testing';
import { ApiMock, buttonNamed, LIBRARY, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { builtIns, member, space, user } from '../../../testing/access';
import { AccountsPageComponent } from '../accounts-page.component';
import { QuotaList, QuotaView } from '../access.models';
import { gigabytesOf, megabytesOf, usageLine } from './quota-parts';

const GB = 1024 ** 3;

let api: ApiMock;
let element: HTMLElement;

function view(overrides: Partial<QuotaView> = {}): QuotaView {
    return {
        userId: 2,
        userName: 'anna',
        displayName: null,
        home: 'Homes/anna',
        usedBytes: 3 * GB,
        limitBytes: 10 * GB,
        ownLimitMegabytes: null,
        countedAt: '2026-12-07T10:00:00Z',
        ...overrides,
    };
}

async function open(list: QuotaList): Promise<void> {
    const library = builtIns(LIBRARY.id, 10);
    api.users.mockResolvedValue([user(2, 'anna', { groups: [member(library[1])] })]);
    api.groups.mockResolvedValue(library);
    api.tenants.mockResolvedValue([space(LIBRARY.id, 'Library')]);
    api.quotas.mockResolvedValue(list);
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api);
    const fixture = TestBed.createComponent(AccountsPageComponent);
    element = fixture.nativeElement;
    await settle();
}

function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
}

beforeEach(() => (api = mockApi()));
afterEach(() => vi.restoreAllMocks());

describe('quota parts', () => {
    it('reads gigabytes typed as megabytes, and back', () => {
        expect(megabytesOf('2.5')).toBe(2560);
        expect(megabytesOf('2,5')).toBe(2560);
        expect(megabytesOf('0')).toBeNull();
        expect(megabytesOf('lots')).toBeNull();
        expect(gigabytesOf(51200)).toBe('50');
        expect(gigabytesOf(null)).toBe('');
    });

    it("says what an account's home folder holds", () => {
        expect(usageLine(view())).toBe('Home folder: 3 GB of 10 GB');
        expect(usageLine(view({ limitBytes: null }))).toBe('Home folder: 3 GB, no limit');
        expect(usageLine(view({ usedBytes: null }))).toBe('Home folder not counted yet');
        expect(usageLine(view({ home: null }))).toBe('No home folder, so nothing is counted');
    });
});

describe('storage limits on Accounts', () => {
    it("shows each account's home folder and saves the space's default", async () => {
        await open({ defaultMegabytes: 10240, accounts: [view({ usedBytes: 11 * GB })] });
        api.setDefaultQuota.mockResolvedValue({ defaultMegabytes: 20480, accounts: [view()] });

        const quota = element.querySelector<HTMLElement>('.access-quota')!;
        expect(quota.textContent).toBe('Home folder: 11 GB of 10 GB');
        expect(quota.classList).toContain('full');
        expect(element.querySelector<HTMLInputElement>('#space-quota-default')!.value).toBe('10');
        type('#space-quota-default', '20');
        buttonNamed(element, 'Save')!.click();
        await settle();

        expect(api.setDefaultQuota).toHaveBeenCalledWith(20480);
        buttonNamed(element, 'Count again')!.click();
        expect(api.countQuotas).toHaveBeenCalled();
    });

    it("saves an account's own limit with the account, and keeps the sheet open on a size that isn't one", async () => {
        await open({ defaultMegabytes: 10240, accounts: [view()] });
        api.updateUser.mockResolvedValue(user(2, 'anna'));
        api.setQuota.mockResolvedValue(view({ ownLimitMegabytes: 2560 }));

        buttonNamed(element, 'Edit')!.click();
        await settle();
        const select = element.querySelector<HTMLSelectElement>(`#quota-${LIBRARY.id}`)!;
        expect(select.selectedOptions[0].textContent).toContain("The space's default (10 GB)");
        expect(element.querySelector('.account-quota')!.textContent).toContain('“Homes/anna” holds 3 GB');
        select.value = 'own';
        select.dispatchEvent(new Event('change'));
        await settle();
        const editor = element.querySelector<HTMLElement>('sfe-account-editor')!;
        type('.account-quota-size', 'lots');
        buttonNamed(editor, 'Save')!.click();
        await settle();
        expect(element.querySelector('.account-quota .field-error')!.textContent).toContain('gigabytes');
        expect(api.setQuota).not.toHaveBeenCalled();

        type('.account-quota-size', '2.5');
        buttonNamed(editor, 'Save')!.click();
        await settle();

        expect(api.setQuota).toHaveBeenCalledWith(2, 2560, null);
    });
});
