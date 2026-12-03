import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ProviderSetup } from '../core/models/connection.models';
import { SettingState } from '../core/models/setting.models';
import { IconComponent } from '../shared/icon.component';
import { ProviderSetupComponent } from './provider-setup.component';

/**
 * Administration › Connections › Providers: every kind of storage this server knows, set up or not
 * (`api/connections/providers`), one tab each with its setup. The settings' states say which fields the
 * configuration fixes.
 */
@Component({
    selector: 'sfe-providers',
    imports: [IconComponent, ProviderSetupComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'providers' },
    templateUrl: './providers.component.html',
})
export class ProvidersComponent implements OnInit {
    private readonly api = inject(Api);

    protected readonly providers = signal<ProviderSetup[]>([]);
    protected readonly states = signal<Record<string, SettingState> | null>(null);
    protected readonly loaded = signal(false);
    protected readonly loadError = signal<string | null>(null);
    /** The kind whose tab is open; the first while none is picked (or the one picked is gone). */
    private readonly picked = signal<string | null>(null);
    protected readonly shown = computed<ProviderSetup | null>(() => {
        const all = this.providers();
        return all.find((setup) => setup.kind === this.picked()) ?? all[0] ?? null;
    });

    ngOnInit(): void {
        void this.load();
    }

    protected select(kind: string): void {
        this.picked.set(kind);
    }

    /** Arrow keys, Home and End move between the tabs (the WAI-ARIA tabs pattern); Tab goes into the panel. */
    protected onTabKey(event: KeyboardEvent): void {
        const kinds = this.providers().map((setup) => setup.kind);
        const index = kinds.indexOf(this.shown()?.kind ?? '');
        const target = (
            { ArrowLeft: index - 1, ArrowRight: index + 1, Home: 0, End: kinds.length - 1 } as Record<string, number>
        )[event.key];
        if (target === undefined) return;
        event.preventDefault();
        const kind = kinds[(target + kinds.length) % kinds.length];
        this.select(kind);
        (event.currentTarget as HTMLElement).querySelector<HTMLElement>(`[data-tab="${kind}"]`)?.focus();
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
