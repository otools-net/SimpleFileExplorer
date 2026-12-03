import { effect, inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { Rights } from '../core/rights';
import { ToastService } from '../core/feedback/toast.service';

/** A sign-in from an address the account's other sessions never used, as `GET me/sessions/new-sign-ins` tells it. */
export interface NewSignIn {
    id: string;
    created: string;
    address: string | null;
    browser: string | null;
}

/** Per browser and account: the sign-ins already told (local storage; nothing secret). */
const TOLD_KEY = (userId: number) => `sfe.newSignIns.${userId}`;

/**
 * Tells the signed-in account, once per browser, of its sign-ins from addresses it never used before (audit B3, plan
 * 5.2c): "New sign-in from …: not you?", with a link to its sessions, where it ends that one or signs out everywhere.
 * Asked once per tab, when an account with `account.sessions` is first known.
 */
@Injectable({ providedIn: 'root' })
export class NewSignInNotices {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly router = inject(Router);
    private readonly toasts = inject(ToastService);
    private askedFor: number | null = null;

    /** Watches for the account; App starts it. */
    start(): void {
        effect(() => {
            const user = this.config.user();
            if (!user || this.askedFor === user.id || !this.config.can(Rights.ownSessions)) return;
            this.askedFor = user.id;
            void this.tell(user.id);
        });
    }

    /** Asks the server and tells what this browser wasn't told yet. */
    async tell(userId: number): Promise<void> {
        let signIns: NewSignIn[];
        try {
            signIns = await this.api.newSignIns();
        } catch {
            return; // Not worth an error: the next load asks again.
        }
        const told = readTold(userId);
        const link = this.router.serializeUrl(
            this.router.createUrlTree(['/admin'], { queryParams: { section: 'account', page: 'password' } }),
        );
        for (const signIn of signIns.filter((each) => !told.includes(each.id))) {
            const where = signIn.address ?? $localize`an unknown address`;
            const browser = signIn.browser ?? $localize`an unknown browser`;
            this.toasts.show(
                $localize`New sign-in to your account from ${where}:address: (${browser}:browser:). Not you? End that \
session, or sign out everywhere and change your password.`,
                {
                    level: 'warning',
                    timeout: 30_000,
                    action: { label: $localize`Sessions`, title: $localize`See your account's sessions`, link },
                },
            );
            told.push(signIn.id);
        }
        writeTold(userId, told.slice(-50));
    }
}

function readTold(userId: number): string[] {
    try {
        const kept = JSON.parse(localStorage.getItem(TOLD_KEY(userId)) ?? '[]') as unknown;
        return Array.isArray(kept) ? kept.filter((id): id is string => typeof id === 'string') : [];
    } catch {
        return [];
    }
}

function writeTold(userId: number, told: string[]): void {
    try {
        localStorage.setItem(TOLD_KEY(userId), JSON.stringify(told));
    } catch {
        // Private mode, storage full: told again next time, no harm.
    }
}
