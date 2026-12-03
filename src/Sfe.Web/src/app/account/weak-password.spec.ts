import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { ToastService } from '../core/feedback/toast.service';
import { tellWeakPassword, WEAK_PASSWORD_TIMEOUT } from './weak-password';

describe('tellWeakPassword', () => {
    beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([])] }));
    afterEach(() => TestBed.resetTestingModule());

    it('asks to change the password, with a link to My account › Password, without forcing', () => {
        const toasts = TestBed.inject(ToastService);

        tellWeakPassword(toasts, TestBed.inject(Router));

        const toast = toasts.toasts().at(-1)!;
        expect(toast.level).toBe('warning');
        expect(toast.message).toContain('easy to guess');
        expect(toast.action?.link).toBe('/admin?section=account&page=password');
        expect(WEAK_PASSWORD_TIMEOUT).toBeGreaterThan(10_000);
    });
});
