import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { IconComponent } from '../shared/icon.component';
import { SecondStepComponent } from './second-step.component';
import { PasskeysComponent } from './passkeys/passkeys.component';

/**
 * The page a signed-in account reaches when the server requires a second step it hasn't turned on
 * (`Sfe:Security:RequireSecondStep`, 403 `second-step-required`, plan 5.3d): nothing else answers it until it does.
 * A passkey added there meets it too. Once on, back to the app; or sign out.
 */
@Component({
    selector: 'sfe-second-step-page',
    imports: [IconComponent, SecondStepComponent, PasskeysComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'account-page' },
    template: `
        <section class="account-card">
            <header class="account-head">
                <span class="brand"><svg sfeIcon="folder"></svg><span translate="no">SFE</span></span>
                <h1 i18n>Turn on the second step</h1>
            </header>
            <p class="account-hint" i18n>
                Your account needs a second step at sign-in: this server asks it of accounts like yours, or an
                administrator asked you for a new one. It is a code from an app on your phone, typed after the
                password, or a passkey. Turn one of them on to go on.
            </p>
            <sfe-second-step (turnedOn)="goOn()" />
            <h2 class="access-subhead" i18n>Or use a passkey</h2>
            <sfe-passkeys (added)="goOn()" />
            <button type="button" class="button" (click)="signOut()" i18n>Sign out</button>
        </section>
    `,
})
export class SecondStepPageComponent {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly router = inject(Router);

    constructor() {
        inject(Title).setTitle($localize`Second step – SFE`);
    }

    protected goOn(): void {
        this.config.clear();
        void this.router.navigateByUrl('/', { replaceUrl: true });
    }

    protected async signOut(): Promise<void> {
        try {
            await this.api.signOut();
        } finally {
            this.config.clear();
            void this.router.navigate(['/login'], { replaceUrl: true });
        }
    }
}
