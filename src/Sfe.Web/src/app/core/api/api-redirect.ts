import { Router } from '@angular/router';

/**
 * Opens the page a refused request calls for (`Api.send`): the sign-in page for want of a session (401), the setup
 * page before the server is set up (503 `setup-required`), the update page while the install waits for its update
 * (503 `migration-required`), the page saying a Local server answers its own computer only (403 `local-only`), the
 * page turning on the second step the server requires (403 `second-step-required`), the page changing a password an
 * administrator asked to change (403 `password-change-required`).
 * Anything else: nothing.
 */
export function redirectAfterRefusal(router: Router, status: number, type: string | null): void {
    const page = router.url.split('?')[0];
    if (status === 401) {
        if (!SIGN_IN_FREE.includes(page))
            void router.navigate(['/login'], { queryParams: { return: router.url === '/' ? null : router.url } });
        return;
    }
    const target = REFUSAL_PAGES[`${status} ${type}`];
    if (target && page !== target.page && !target.stays.includes(page)) void router.navigate([target.page]);
}

/** The pages a request without a session leaves where they are: they work signed out. */
const SIGN_IN_FREE: readonly string[] = ['/login', '/setup', '/migration'];

/** The page of each other refusal (status and problem type), and the pages besides it that it leaves alone. */
const REFUSAL_PAGES: Readonly<Record<string, { page: string; stays: readonly string[] }>> = {
    '403 password-change-required': { page: '/password-change', stays: [] },
    '403 second-step-required': { page: '/second-step', stays: [] },
    '403 local-only': { page: '/local-only', stays: ['/login'] },
    '503 migration-required': { page: '/migration', stays: [] },
    '503 setup-required': { page: '/setup', stays: [] },
};
