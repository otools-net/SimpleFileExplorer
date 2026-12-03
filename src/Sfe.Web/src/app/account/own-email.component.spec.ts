import { TestBed } from '@angular/core/testing';
import { Api, ApiError } from '../core/api/api.service';
import { OwnEmailComponent, OwnEmailStatus } from './own-email.component';

describe('OwnEmailComponent', () => {
    let status: OwnEmailStatus;
    const api = {
        ownEmail: vi.fn(async () => status),
        beginOwnEmail: vi.fn(async (email: string) => ({
            ...status,
            pending: email,
            pendingUntil: '2026-12-01T12:15:00Z',
        })),
        confirmOwnEmail: vi.fn(async () => ({ ...status, email: 'ann@example.org', pending: null })),
        removeOwnEmail: vi.fn(async () => ({ ...status, email: null })),
    };

    beforeEach(() => {
        status = { email: 'ann@example.com', pending: null, pendingUntil: null, canSet: true, mailOn: true };
        Object.values(api).forEach((call) => call.mockClear());
        TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    });

    afterEach(() => TestBed.resetTestingModule());

    async function render() {
        const fixture = TestBed.createComponent(OwnEmailComponent);
        const element = fixture.nativeElement as HTMLElement;
        const settle = async () => {
            for (let i = 0; i < 2; i++) {
                await fixture.whenStable();
                fixture.detectChanges();
            }
        };
        fixture.detectChanges();
        await settle();
        return { element, settle };
    }

    function button(element: HTMLElement, text: string): HTMLButtonElement | undefined {
        return [...element.querySelectorAll('button')].find((each) => each.textContent?.includes(text));
    }

    function type(element: HTMLElement, selector: string, value: string): void {
        const input = element.querySelector<HTMLInputElement>(selector)!;
        input.value = value;
        input.dispatchEvent(new Event('input'));
    }

    it('sends a code to a new address with the password, then confirms it with the code', async () => {
        const { element, settle } = await render();
        expect(element.querySelector('.own-email-current')!.textContent).toContain('ann@example.com');

        button(element, 'Change')!.click();
        await settle();
        type(element, '#own-email-new', ' ann@example.org ');
        type(element, '#own-email-password', 'secret');
        element.querySelector('form')!.dispatchEvent(new Event('submit'));
        await settle();
        expect(api.beginOwnEmail).toHaveBeenCalledWith('ann@example.org', 'secret');
        expect(element.querySelector('.own-email-code')!.textContent).toContain('ann@example.org');

        type(element, '#own-email-code', ' abcd-efgh-jkmn-pqrs ');
        element.querySelector('.own-email-code')!.dispatchEvent(new Event('submit'));
        await settle();
        expect(api.confirmOwnEmail).toHaveBeenCalledWith('abcd-efgh-jkmn-pqrs');
        expect(element.querySelector('.own-email-code')).toBeNull();
        expect(element.querySelector('.own-email-current')!.textContent).toContain('ann@example.org');
    });

    it('shows a wrong password under its field', async () => {
        api.removeOwnEmail.mockRejectedValueOnce(
            new ApiError(400, 'x', { password: ['This is not the current password.'] }),
        );
        const { element, settle } = await render();

        button(element, 'Remove')!.click();
        await settle();
        type(element, '#own-email-remove-password', 'guess');
        element.querySelector('form')!.dispatchEvent(new Event('submit'));
        await settle();

        expect(element.querySelector('.field-error')!.textContent).toContain('not the current password');
    });

    it('offers no change when the server sends no mail, nor to an account of a sign-in directory', async () => {
        status = { ...status, mailOn: false };
        const { element } = await render();
        expect(button(element, 'Change')).toBeUndefined();
        expect(button(element, 'Remove')).toBeDefined();
        expect(element.textContent).toContain("doesn't send e-mail");

        TestBed.resetTestingModule();
        TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
        status = { ...status, mailOn: true, canSet: false };
        const directory = await render();
        expect(directory.element.querySelector('button')).toBeNull();
        expect(directory.element.textContent).toContain('sign-in directory');
    });
});
