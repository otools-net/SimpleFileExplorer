import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { Api } from '../core/api.service';
import { ProviderSetup } from '../core/connection.models';
import { SettingState } from '../core/setting.models';
import { IconComponent } from '../shared/icon.component';
import { ProviderSetupComponent } from './provider-setup.component';

/**
 * Administration › Connections › Providers: every kind of storage this server knows, set up or not
 * (`api/connections/providers`), each with its setup. The settings' states say which fields the configuration
 * fixes.
 */
@Component({
    selector: 'sfe-providers',
    imports: [IconComponent, ProviderSetupComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'providers' },
    template: `
        @if (loadError(); as error) {
            <p class="form-error">{{ error }}</p>
        }
        @for (setup of providers(); track setup.kind) {
            <section class="provider" [attr.data-kind]="setup.kind">
                <h3>
                    <svg [sfeIcon]="setup.icon"></svg>
                    {{ setup.name }}
                    <span class="access-badge" data-state>
                        @if (setup.offered) {
                            <ng-container i18n="a kind of storage that can be connected">Offered</ng-container>
                        } @else if (!setup.allowed) {
                            <ng-container i18n="a kind of storage the settings don't allow">Not allowed</ng-container>
                        } @else {
                            <ng-container i18n="a kind of storage not set up yet">Not set up</ng-container>
                        }
                    </span>
                </h3>
                <sfe-provider-setup [setup]="setup" [states]="states()" (changed)="load()" />
            </section>
        } @empty {
            @if (loaded()) {
                <p class="field-hint" i18n>This server knows no kind of storage.</p>
            }
        }
    `,
})
export class ProvidersComponent implements OnInit {
    private readonly api = inject(Api);

    protected readonly providers = signal<ProviderSetup[]>([]);
    protected readonly states = signal<Record<string, SettingState> | null>(null);
    protected readonly loaded = signal(false);
    protected readonly loadError = signal<string | null>(null);

    ngOnInit(): void {
        void this.load();
    }

    async load(): Promise<void> {
        try {
            const [providers, settings] = await Promise.all([
                this.api.connectionProviders(),
                this.api.settings('server').catch(() => null),
            ]);
            this.providers.set(providers);
            this.states.set(settings?.keys ?? null);
            this.loadError.set(null);
        } catch (error) {
            this.loadError.set($localize`Could not load the providers: ${(error as Error).message}:reason:`);
        } finally {
            this.loaded.set(true);
        }
    }
}
