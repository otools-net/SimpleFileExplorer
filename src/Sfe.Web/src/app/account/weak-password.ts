import { Router } from '@angular/router';
import { ToastService } from '../core/feedback/toast.service';

/** How long the notice stays: it asks for something, read before it goes (it stays in the notification centre). */
export const WEAK_PASSWORD_TIMEOUT = 20_000;

/**
 * Tells an account it signed in with a password the server would no longer take as a new one (`passwordWeak` of the
 * sign-in's answer: too short for it, among the commonest, its own name). It still works: the notice only asks, with a
 * link to My account › Password.
 */
export function tellWeakPassword(toasts: ToastService, router: Router): void {
    const link = router.serializeUrl(
        router.createUrlTree(['/admin'], { queryParams: { section: 'account', page: 'password' } }),
    );
    toasts.show(
        $localize`Your password is easy to guess: it is short or one of the most used. Choose a longer one, unlike \
any other you use.`,
        {
            level: 'warning',
            timeout: WEAK_PASSWORD_TIMEOUT,
            action: { label: $localize`Change it`, title: $localize`Change your password on My account`, link },
        },
    );
}
