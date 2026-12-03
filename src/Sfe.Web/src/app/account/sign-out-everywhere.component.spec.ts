import { TestBed } from '@angular/core/testing';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { SignOutEverywhereComponent } from './sign-out-everywhere.component';

describe('SignOutEverywhereComponent', () => {
    const api = { signOutEverywhere: vi.fn(async () => ({})), signOutAccount: vi.fn(async () => undefined) };

    beforeEach(() => {
        api.signOutEverywhere.mockClear();
        api.signOutAccount.mockClear();
        TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    });

    afterEach(() => {
        vi.restoreAllMocks();
        TestBed.resetTestingModule();
    });

    async function click(account: { id: number; name: string } | null, answer: boolean): Promise<void> {
        vi.spyOn(window, 'confirm').mockReturnValue(answer);
        const fixture = TestBed.createComponent(SignOutEverywhereComponent);
        fixture.componentRef.setInput('account', account);
        fixture.detectChanges();
        (fixture.nativeElement as HTMLElement).querySelector('button')!.click();
        await fixture.whenStable();
    }

    it("ends one's own sessions once confirmed", async () => {
        await click(null, true);

        expect(api.signOutEverywhere).toHaveBeenCalledOnce();
        expect(TestBed.inject(ToastService).toasts().at(-1)!.message).toContain('other browsers');
    });

    it("ends another account's sessions, by its id", async () => {
        await click({ id: 7, name: 'Sam' }, true);

        expect(api.signOutAccount).toHaveBeenCalledWith(7);
        expect(window.confirm).toHaveBeenCalledWith(expect.stringContaining('Sam'));
    });

    it('does nothing when the question is declined', async () => {
        await click(null, false);

        expect(api.signOutEverywhere).not.toHaveBeenCalled();
    });
});
