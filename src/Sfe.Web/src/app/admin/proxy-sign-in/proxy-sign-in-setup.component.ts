import { ChangeDetectionStrategy, Component, effect, inject, signal, untracked } from '@angular/core';
import { ProxySignInStatus } from '../admin.models';
import { Api } from '../../core/api/api.service';
import { SettingsForm } from '../../settings/settings-form.service';

/**
 * Administration › System › Proxy sign-in, under the settings: whether a trusted proxy's header signs people in (or
 * what is missing), the proxies trusted, and what the administrator's own request showed (the address that it came
 * from, and the person that its headers named), to set the proxy up (agents/docs/features/proxy-sign-in.md). Read
 * again each time the settings are saved.
 */
@Component({
    selector: 'sfe-proxy-sign-in-setup',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'proxy-sign-in-setup settings-form' },
    templateUrl: './proxy-sign-in-setup.component.html',
})
export class ProxySignInSetupComponent {
    private readonly api = inject(Api);
    private readonly form = inject(SettingsForm);

    protected readonly status = signal<ProxySignInStatus | null>(null);

    constructor() {
        // Loaded, then again once a save leaves nothing unsaved: the status follows the settings saved.
        effect(() => {
            if (this.form.loaded() && !this.form.changed()) untracked(() => void this.load());
        });
    }

    protected async load(): Promise<void> {
        try {
            this.status.set(await this.api.proxySignInStatus());
        } catch {
            this.status.set(null);
        }
    }
}
