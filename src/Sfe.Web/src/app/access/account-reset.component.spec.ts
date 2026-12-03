import { TestBed } from '@angular/core/testing';
import { Api } from '../core/api/api.service';
import { mockApi, type ApiMock } from '../../testing/fakes';
import { AccountResetComponent, type ResetTarget } from './account-reset.component';

describe('AccountResetComponent', () => {
    let api: ApiMock;

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    });

    afterEach(() => TestBed.resetTestingModule());

    async function render(account: ResetTarget) {
        const fixture = TestBed.createComponent(AccountResetComponent);
        fixture.componentRef.setInput('account', account);
        const element = fixture.nativeElement as HTMLElement;
        const settle = async () => {
            for (let i = 0; i < 2; i++) {
                await fixture.whenStable();
                fixture.detectChanges();
            }
        };
        fixture.detectChanges();
        await settle();
        const button = (text: string) =>
            [...element.querySelectorAll('button')].find((each) => each.textContent?.includes(text));
        return { element, settle, button };
    }

    it('makes a code to hand over and shows it once, with the link of the sign-in page', async () => {
        api.resetAccountPassword.mockResolvedValue({
            sent: false,
            code: 'AB2C-DE3F-GH4J-KM5N',
            expires: '2026-12-02T12:00:00Z',
        });
        const { element, settle, button } = await render({ id: 4, name: 'ann b', hasAddress: false });

        expect(button('Send a reset e-mail')).toBeUndefined();
        button('Make a reset code')!.click();
        await settle();

        expect(api.resetAccountPassword).toHaveBeenCalledWith(4, false);
        expect(element.querySelector('.account-reset-code code')!.textContent).toBe('AB2C-DE3F-GH4J-KM5N');
        const writeText = vi.fn(async () => undefined);
        Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
        button('Copy the link')!.click();
        await settle();
        expect(writeText).toHaveBeenCalledWith(expect.stringMatching(/\/reset#u=ann%20b&c=AB2C-DE3F-GH4J-KM5N$/));
    });

    it('mails a code to an account with an address', async () => {
        api.resetAccountPassword.mockResolvedValue({ sent: true, code: null, expires: null });
        const { element, settle, button } = await render({ id: 4, name: 'ann', hasAddress: true });

        button('Send a reset e-mail')!.click();
        await settle();

        expect(api.resetAccountPassword).toHaveBeenCalledWith(4, true);
        expect(element.querySelector('.account-reset-code')).toBeNull();
    });
});
