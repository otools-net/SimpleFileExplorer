import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { Api, ApiError } from '../core/api/api.service';
import { mockApi, type ApiMock } from '../../testing/fakes';
import type { SessionInfo } from '../core/models/access.models';
import { PasswordChangePageComponent } from './password-change-page.component';

describe('PasswordChangePageComponent', () => {
    let api: ApiMock;

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    });

    afterEach(() => TestBed.resetTestingModule());

    async function render() {
        const fixture = TestBed.createComponent(PasswordChangePageComponent);
        const element = fixture.nativeElement as HTMLElement;
        const settle = async () => {
            for (let i = 0; i < 2; i++) {
                await fixture.whenStable();
                fixture.detectChanges();
            }
        };
        const type = (selector: string, value: string) => {
            const input = element.querySelector<HTMLInputElement>(selector)!;
            input.value = value;
            input.dispatchEvent(new Event('input'));
        };
        fixture.detectChanges();
        await settle();
        return { element, settle, type };
    }

    it('changes the password, then goes back to the app', async () => {
        const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
        api.changePassword.mockResolvedValue({} as SessionInfo);
        const { element, settle, type } = await render();

        type('#change-current', 'given-by-admin-1');
        type('#change-password', 'my-own-password-2');
        type('#change-confirm', 'my-own-password-2');
        element.querySelector('form')!.dispatchEvent(new Event('submit'));
        await settle();

        expect(api.changePassword).toHaveBeenCalledWith('given-by-admin-1', 'my-own-password-2');
        expect(navigateByUrl).toHaveBeenCalledWith('/', { replaceUrl: true });
    });

    it('shows a refused password under its field and stays', async () => {
        const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
        api.changePassword.mockRejectedValue(new ApiError(400, 'x', { password: ['Too short.'] }));
        const { element, settle, type } = await render();

        type('#change-current', 'given-by-admin-1');
        type('#change-password', 'short');
        type('#change-confirm', 'short');
        element.querySelector('form')!.dispatchEvent(new Event('submit'));
        await settle();

        expect(element.querySelector('.field-error')!.textContent).toContain('Too short.');
        expect(navigateByUrl).not.toHaveBeenCalled();
    });
});
