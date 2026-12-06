import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { Api } from './api/api.service';
import { forgetReceived } from './browser/received-inbox';
import { ConfigService } from './config.service';
import { ToastService } from './feedback/toast.service';

/** Ending the session or moving it to another space of the account (the ⋮ menu), with a toast when it fails. */
@Injectable({ providedIn: 'root' })
export class SessionActions {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly router = inject(Router);
    private readonly toasts = inject(ToastService);

    async signOut(): Promise<void> {
        try {
            const answer = await this.api.signOut();
            this.config.clear();
            // Files shared to SFE and not uploaded yet stay on this device only until then (the installed app).
            await forgetReceived();
            // A session that a trusted proxy opened: the proxy would sign the browser in again, unless it signs out
            // there too (agents/docs/features/proxy-sign-in.md).
            if (answer?.signOutAddress) {
                window.location.assign(answer.signOutAddress);
                return;
            }
            await this.router.navigate(['/login']);
        } catch (error) {
            this.toasts.error($localize`Could not sign out: ${(error as Error).message}:reason:`);
        }
    }

    /** Another space of the account: the page starts again there (its library, settings and tags are its own). */
    async switchTo(slug: string): Promise<void> {
        try {
            await this.api.switchTenant(slug);
            window.location.assign(document.baseURI);
        } catch (error) {
            this.toasts.error($localize`Could not switch to another space: ${(error as Error).message}:reason:`);
        }
    }
}
