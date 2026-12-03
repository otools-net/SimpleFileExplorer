import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { NewSignIn, NewSignInNotices } from './new-sign-ins';

describe('NewSignInNotices', () => {
    const signIn = (id: string): NewSignIn => ({
        id,
        created: '2026-12-01T10:00:00Z',
        address: '203.0.113.9',
        browser: 'Chrome on Android',
    });
    const api = { newSignIns: vi.fn(async () => [signIn('a'), signIn('b')]) };

    beforeEach(() => {
        localStorage.clear();
        api.newSignIns.mockClear();
        TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: Api, useValue: api }] });
    });

    afterEach(() => TestBed.resetTestingModule());

    it('tells each new sign-in once per browser, with a link to the sessions', async () => {
        const notices = TestBed.inject(NewSignInNotices);
        const toasts = TestBed.inject(ToastService);

        await notices.tell(7);
        const first = toasts.toasts().length;
        await notices.tell(7);

        expect(first).toBe(2);
        expect(toasts.toasts()).toHaveLength(2);
        expect(toasts.toasts()[0].message).toContain('203.0.113.9');
        expect(toasts.toasts()[0].message).toContain('Chrome on Android');
        expect(toasts.toasts()[0].action?.link).toBe('/admin?section=account&page=password');
    });

    it("keeps another account's apart", async () => {
        const notices = TestBed.inject(NewSignInNotices);

        await notices.tell(7);
        await notices.tell(8);

        expect(TestBed.inject(ToastService).toasts()).toHaveLength(4);
    });
});
