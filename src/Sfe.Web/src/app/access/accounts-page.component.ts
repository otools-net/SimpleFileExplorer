import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal, viewChild } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { formatDate } from '../core/format';
import { GroupInfo, QuotaList, QuotaView, UserInfo } from './access.models';
import { Rights } from '../core/rights';
import { ToastService } from '../core/feedback/toast.service';
import { valueOf } from '../shared/events';
import { HelpComponent } from '../shared/help.component';
import { IconComponent } from '../shared/icon.component';
import { AccountEditorComponent } from './account-editor.component';
import { groupNamesIn, SpaceRef } from './access-parts';
import { SpaceQuotasComponent } from './quotas/space-quotas.component';
import { isFull, usageLine } from './quotas/quota-parts';

/** The spaces of `groups`, in the order of `known` (the first space, then by name), by their names there. */
function spacesOf(groups: GroupInfo[], known: SpaceRef[]): SpaceRef[] {
    const ids = new Set(groups.map((group) => group.tenantId));
    const named = known.filter((space) => ids.has(space.id)).map((space) => ({ id: space.id, name: space.name }));
    const unnamed = [...ids]
        .filter((id) => !named.some((space) => space.id === id))
        .map((id) => ({ id, name: $localize`Space ${id}:id:` }));
    return [...named, ...unnamed];
}

/** An account's groups in one space, for its row. */
interface SpaceLine {
    space: string;
    groups: string[];
}

/**
 * Administration › Spaces & accounts › Accounts: every account of the server with its spaces and its groups in each
 * (server administrators), or the accounts of the session's space (its administrators). Create, change, disable and
 * delete them; the editor puts an account in spaces and groups.
 */
@Component({
    selector: 'sfe-accounts-page',
    imports: [IconComponent, HelpComponent, AccountEditorComponent, SpaceQuotasComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'access-page' },
    templateUrl: './accounts-page.component.html',
})
export class AccountsPageComponent implements OnInit {
    private readonly api = inject(Api);
    protected readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);

    protected readonly editor = viewChild.required(AccountEditorComponent);

    protected readonly users = signal<UserInfo[]>([]);
    protected readonly groups = signal<GroupInfo[]>([]);
    protected readonly spaces = signal<SpaceRef[]>([]);
    protected readonly loaded = signal(false);
    protected readonly error = signal<string | null>(null);
    protected readonly filter = signal('');
    /** The storage of the session's space (agents/docs/features/quotas.md); null when it can't be read. */
    protected readonly quotas = signal<QuotaList | null>(null);
    private readonly quotaOf = computed(
        () => new Map((this.quotas()?.accounts ?? []).map((view) => [view.userId, view] as const)),
    );
    protected readonly usageLine = usageLine;
    protected readonly isFull = isFull;

    protected readonly newServerWideTitle = $localize`Create an account, and choose its spaces and groups`;
    protected readonly newInSpaceTitle = $localize`Create an account in this space`;

    protected readonly valueOf = valueOf;
    protected readonly formatDate = formatDate;

    /** Server administrators see and change every account, in every space. */
    protected readonly serverWide = computed(() => this.config.can(Rights.manageUsers));
    protected readonly shown = computed(() => {
        const filter = this.filter().trim().toLocaleLowerCase();
        return filter
            ? this.users().filter((user) =>
                  `${user.userName} ${user.displayName ?? ''}`.toLocaleLowerCase().includes(filter),
              )
            : this.users();
    });

    ngOnInit(): Promise<void> {
        return this.load();
    }

    async load(): Promise<void> {
        try {
            const serverWide = this.serverWide();
            const [users, groups, spaces] = await Promise.all([
                this.api.users(serverWide),
                this.api.groups(serverWide),
                // Disabled spaces too, by their names: the session only lists those it can open.
                serverWide && this.config.can(Rights.manageTenants) ? this.api.tenants() : Promise.resolve(null),
            ]);
            this.users.set(users);
            this.groups.set(groups);
            void this.loadQuotas();
            const tenant = this.config.tenant();
            this.spaces.set(
                serverWide
                    ? spacesOf(groups, spaces ?? this.config.config()?.tenants ?? [])
                    : tenant
                      ? [{ id: tenant.id, name: tenant.name }]
                      : [],
            );
            this.error.set(null);
        } catch (error) {
            this.error.set((error as Error).message);
        } finally {
            this.loaded.set(true);
        }
    }

    /** The storage of the session's space; the page works without it. */
    async loadQuotas(): Promise<void> {
        try {
            this.quotas.set(await this.api.quotas());
        } catch {
            this.quotas.set(null);
        }
    }

    /** The account's storage in the session's space, if it is in it. */
    protected quotaFor(user: UserInfo): QuotaView | undefined {
        return this.quotaOf().get(user.id);
    }

    /** The account's spaces among those listed, with its groups in each. */
    protected spaceLines(user: UserInfo): SpaceLine[] {
        return this.spaces()
            .filter((space) => user.groups.some((group) => group.tenantId === space.id))
            .map((space) => ({ space: space.name, groups: groupNamesIn(user, space.id, this.groups()) }));
    }

    /** Its spaces a space's administrator doesn't see. */
    protected otherSpaces(user: UserInfo): number {
        const listed = new Set(this.spaces().map((space) => space.id));
        return new Set(user.groups.filter((group) => !listed.has(group.tenantId)).map((group) => group.tenantId)).size;
    }

    /** A space's administrator takes an account other spaces share out of the space rather than deleting it. */
    protected removesOnly(user: UserInfo): boolean {
        return !this.serverWide() && (this.otherSpaces(user) > 0 || user.isServerAdmin);
    }

    protected removeTitle(user: UserInfo): string {
        return this.removesOnly(user)
            ? $localize`Take ${user.userName}:name: out of this space; its other spaces keep the account (asks first)`
            : $localize`Delete the account ${user.userName}:name: (asks first)`;
    }

    protected async remove(user: UserInfo): Promise<void> {
        const outOnly = this.removesOnly(user);
        if (
            !confirm(
                outOnly
                    ? $localize`Take “${user.userName}:name:” out of this space? \
The account stays in its other spaces.`
                    : $localize`Delete the account “${user.userName}:name:”? It can no longer sign in anywhere. \
Its preferences go with it; the tags it set stay. This cannot be undone.`,
            )
        )
            return;
        try {
            await this.api.deleteUser(user.id);
            this.toasts.show(
                outOnly
                    ? $localize`“${user.userName}:name:” is no longer in this space.`
                    : $localize`Account “${user.userName}:name:” deleted.`,
            );
            await this.load();
        } catch (error) {
            const reason = (error as Error).message;
            this.toasts.error(
                outOnly
                    ? $localize`Could not take “${user.userName}:name:” out of this space: ${reason}:reason:`
                    : $localize`Could not delete the account “${user.userName}:name:”: ${reason}:reason:`,
            );
        }
    }
}
