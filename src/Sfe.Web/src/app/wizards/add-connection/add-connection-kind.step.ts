import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api/api.service';
import { ConnectionKind } from '../../core/models/config.models';
import { ConfigService } from '../../core/config.service';
import { ProviderSetup } from '../../core/models/connection.models';
import { Rights } from '../../core/rights';
import { injectWizard } from '../wizard-context';
import { AddConnectionDraft, settingUp, withMethod } from './add-connection-draft';

/**
 * The kind of storage: one of those this server offers, or, for who may change the server's settings
 * (`server.settings`), one not set up yet, whose app's settings the next step asks for
 * (`GET connections/providers`: allowed, not offered, with an app). A kind whose secret is required and not set
 * (Google Drive) is left to the Providers page: the wizard doesn't type secrets.
 */
@Component({
    selector: 'sfe-add-connection-kind',
    imports: [RouterLink],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './add-connection-kind.step.html',
})
export class AddConnectionKindStep implements OnInit {
    private readonly config = inject(ConfigService);
    private readonly api = inject(Api);

    protected readonly wizard = injectWizard<AddConnectionDraft>();
    /** The kinds allowed but not offered yet that have an app to set up: only for `server.settings`. */
    protected readonly toSetUp = signal<ProviderSetup[]>([]);

    protected readonly kinds = computed(() => this.config.config()?.connections?.kinds ?? []);
    protected readonly setsUp = computed(() => this.config.can(Rights.serverSettings));

    ngOnInit(): void {
        if (!this.setsUp()) return;
        this.api.connectionProviders().then(
            (all) => this.toSetUp.set(all.filter(setsUpOnTheWay)),
            // Without the list, only the kinds offered are shown.
            () => undefined,
        );
    }

    /** A kind, with its first way to sign in; the name follows the kind until the person types one. */
    protected pick(kind: ConnectionKind): void {
        this.wizard.change({
            kind: kind.kind,
            kindName: kind.name,
            name: this.followingName(kind.name),
            appFields: [],
            app: {},
            ...withMethod(kind, undefined),
        });
    }

    protected pickToSetUp(setup: ProviderSetup): void {
        this.wizard.change({ ...settingUp(setup), name: this.followingName(setup.name) });
    }

    /** The name typed, or the kind's while the person hasn't typed one. */
    private followingName(kindName: string): string {
        const draft = this.wizard.draft();
        const named = draft.name && draft.name !== draft.kindName;
        return named ? draft.name : kindName;
    }
}

/** A kind allowed, not offered yet, whose app's settings are all the wizard needs to type. */
function setsUpOnTheWay(setup: ProviderSetup): boolean {
    const secretMissing = setup.appSecretRequired && setup.appSecret === 'none';
    return setup.allowed && !setup.offered && setup.fields.length > 0 && !secretMissing;
}
