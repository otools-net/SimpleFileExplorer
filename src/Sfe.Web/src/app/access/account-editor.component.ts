import {
    ChangeDetectionStrategy,
    Component,
    computed,
    inject,
    input,
    output,
    signal,
    viewChild,
    viewChildren,
} from '@angular/core';
import { Api, ApiError } from '../core/api/api.service';
import { UserKind } from '../core/models/access.models';
import { GroupInfo, UserInfo } from './access.models';
import { ToastService } from '../core/feedback/toast.service';
import { ConfigService } from '../core/config.service';
import { checkedOf, valueOf } from '../shared/events';
import { HelpComponent } from '../shared/help.component';
import { SheetComponent } from '../shared/sheet.component';
import { SignOutEverywhereComponent } from '../account/sign-out-everywhere.component';
import { SessionsComponent } from '../account/sessions.component';
import { AccountResetComponent } from './account-reset.component';
import { AccountQuotaComponent } from './quotas/account-quota.component';
import { fieldErrors, SpaceRef, toggled } from './access-parts';
import { icu } from '../core/i18n/icu';

/** An account being created (`id` null) or changed. */
interface AccountDraft {
    id: number | null;
    userName: string;
    displayName: string;
    /** A new password; empty keeps the current one of an existing account. */
    password: string;
    /** Its e-mail address; empty for none. */
    email: string;
    /** With a new password: the account chooses its own at the next sign-in. */
    askPasswordChange: boolean;
    /** An administrator asked for a new password that the account hasn't chosen yet. */
    passwordChangeAsked: boolean;
    /** It has a confirmed e-mail address (as saved). */
    hasAddress: boolean;
    kind: UserKind;
    isServerAdmin: boolean;
    disabled: boolean;
    unlock: boolean;
    local: boolean;
    lockedOut: boolean;
    /** The spaces shown, in order: those the account is in, then those added here. */
    spaceIds: number[];
    /** Its groups in the spaces this editor manages. */
    groupIds: ReadonlySet<number>;
    /** Its groups in other spaces, kept as they are. */
    otherGroupIds: number[];
    /** How many other spaces it is in. */
    otherSpaces: number;
}

/**
 * Creates or changes an account: how it signs in, what kind of account it is, and its spaces with its groups in each.
 * Server administrators (`serverWide`) manage every space and everything about the account; a space's administrator
 * manages that space only, and only the groups there of an account that other spaces share.
 */
@Component({
    selector: 'sfe-account-editor',
    imports: [
        SheetComponent,
        HelpComponent,
        SignOutEverywhereComponent,
        SessionsComponent,
        AccountResetComponent,
        AccountQuotaComponent,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './account-editor.component.html',
})
export class AccountEditorComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);
    private readonly config = inject(ConfigService);

    protected readonly sheet = viewChild.required<SheetComponent>('sheet');
    /** The account's storage limit in each space shown, saved with it. */
    private readonly quotas = viewChildren(AccountQuotaComponent);

    /** The spaces this editor manages: every one for server administrators, else the session's. */
    readonly spaces = input.required<SpaceRef[]>();
    /** The groups of those spaces. */
    readonly groups = input.required<GroupInfo[]>();
    /** A server administrator: every account, every space, server administrators. */
    readonly serverWide = input(false);
    readonly saved = output<UserInfo>();

    protected readonly draft = signal<AccountDraft | null>(null);
    protected readonly source = signal('');
    protected readonly errors = signal<Record<string, string>>({});
    protected readonly problem = signal<string | null>(null);
    protected readonly saving = signal(false);
    /** A reset second step asks for a new one at the next sign-in. */
    protected readonly askNewSecondStep = signal(true);
    protected readonly createTitle = $localize`Create the account`;
    protected readonly saveTitle = $localize`Save the account`;
    protected readonly keepPassword = $localize`Leave empty to keep the current one`;

    protected readonly valueOf = valueOf;
    protected readonly checkedOf = checkedOf;

    /** A space's administrator editing an account other spaces share (or a server administrator): groups only. */
    protected readonly limited = computed(() => {
        const draft = this.draft();
        return Boolean(
            draft && draft.id !== null && !this.serverWide() && (draft.otherSpaces > 0 || draft.isServerAdmin),
        );
    });
    protected readonly shownSpaces = computed(() => {
        const ids = this.draft()?.spaceIds ?? [];
        return ids
            .map((id) => this.spaces().find((space) => space.id === id))
            .filter((space): space is SpaceRef => Boolean(space));
    });
    protected readonly addable = computed(() => {
        const shown = new Set(this.draft()?.spaceIds ?? []);
        return this.limited() ? [] : this.spaces().filter((space) => !shown.has(space.id));
    });

    protected readonly creating = computed(() => this.draft()?.id === null);
    /** The saved account, for its resets by an administrator; null for a new one. */
    protected readonly resetTarget = computed(() => {
        const draft = this.draft();
        return draft?.id == null ? null : { id: draft.id, name: draft.userName, hasAddress: draft.hasAddress };
    });
    protected readonly heading = computed(() =>
        this.creating() ? $localize`New account` : $localize`Edit the account “${this.draft()?.userName ?? ''}:name:”`,
    );

    /** Opens the account, or a new one; `space` puts a new account in that space's Users group. */
    open(user: UserInfo | null, space: number | null = null): void {
        this.draft.set(user ? this.userDraft(user) : this.newDraft(space));
        this.source.set(user?.source ?? 'local');
        this.errors.set({});
        this.problem.set(null);
        this.sheet().open();
    }

    protected groupsOf(space: number): GroupInfo[] {
        return this.groups().filter((group) => group.tenantId === space);
    }

    protected groupsChosenIn(space: number): number {
        const chosen = this.draft()?.groupIds ?? new Set<number>();
        return this.groupsOf(space).filter((group) => chosen.has(group.id)).length;
    }

    protected purpose(group: GroupInfo): string {
        return group.builtIn === 'guests'
            ? $localize`Its rights are those of visitors without an account; an account in it gets them too`
            : icu($localize`{count, plural, one {# right} other {# rights}}`, { count: group.rights.length });
    }

    protected change(changes: Partial<AccountDraft>): void {
        this.draft.update((draft) => draft && { ...draft, ...changes });
    }

    protected toggleGroup(id: number, member: boolean): void {
        this.draft.update((draft) => draft && { ...draft, groupIds: toggled(draft.groupIds, id, member) });
    }

    /** Puts the account in another space, in its Users group to start with. */
    protected addSpace(event: Event): void {
        const select = event.target as HTMLSelectElement;
        const space = Number(select.value);
        select.value = '';
        if (!space) return;
        const start = this.usersGroup(space);
        this.draft.update(
            (draft) =>
                draft && {
                    ...draft,
                    spaceIds: [...draft.spaceIds, space],
                    groupIds: start ? toggled(draft.groupIds, start.id, true) : draft.groupIds,
                },
        );
    }

    protected removeSpace(space: number): void {
        const ids = new Set(this.groupsOf(space).map((group) => group.id));
        this.draft.update(
            (draft) =>
                draft && {
                    ...draft,
                    spaceIds: draft.spaceIds.filter((id) => id !== space),
                    groupIds: new Set([...draft.groupIds].filter((id) => !ids.has(id))),
                },
        );
    }

    /** Resets the account's second step (a lost phone), after asking; a new one asked unless unticked. */
    protected async resetSecondStep(id: number, name: string): Promise<void> {
        const askNew = this.askNewSecondStep();
        const question = askNew
            ? $localize`Reset the second step of ${name}:name:? They must set up a new one at their next sign-in.`
            : $localize`Reset the second step of ${name}:name:? Its password alone will sign it in.`;
        if (!confirm(question)) return;
        try {
            await this.api.turnOffAccountSecondStep(id, askNew);
            this.toasts.success(
                askNew
                    ? $localize`${name}:name: sets up a new second step at the next sign-in.`
                    : $localize`${name}:name: signs in with the password alone now.`,
            );
        } catch (error) {
            if (error instanceof ApiError && error.status === 404) {
                this.toasts.show($localize`${name}:name: has no second step.`);
                return;
            }
            this.toasts.error($localize`Could not reset it: ${(error as Error).message}:reason:`);
        }
    }

    /** Revokes every share link of the account (audit B9), after asking. */
    protected async revokeLinks(id: number, name: string): Promise<void> {
        if (!confirm($localize`Stop every link ${name}:name: gave to external players?`)) return;
        try {
            const count = await this.api.revokeAccountShareLinks(id);
            this.toasts.success($localize`${count}:count: links of ${name}:name: no longer work.`);
        } catch (error) {
            this.toasts.error($localize`Could not revoke the links: ${(error as Error).message}:reason:`);
        }
    }

    protected async save(event?: Event): Promise<void> {
        event?.preventDefault();
        const draft = this.draft();
        if (!draft) return;
        this.saving.set(true);
        this.errors.set({});
        this.problem.set(null);
        const input = {
            userName: draft.userName.trim(),
            displayName: draft.displayName.trim() || null,
            password: draft.password || null,
            email: draft.email.trim(),
            askPasswordChange: Boolean(draft.password) && draft.askPasswordChange && draft.kind !== 'guest',
            kind: draft.kind,
            isServerAdmin: draft.isServerAdmin,
            disabled: draft.disabled,
            unlock: draft.unlock,
            // Server administrators replace every group of the account: those of the spaces not shown go as they are.
            groupIds: [...draft.groupIds, ...(this.serverWide() ? draft.otherGroupIds : [])],
        };
        try {
            const user =
                draft.id === null ? await this.api.createUser(input) : await this.api.updateUser(draft.id, input);
            if (!(await this.saveQuotas())) return;
            this.sheet().close();
            this.toasts.show(
                draft.id === null
                    ? $localize`Account “${input.userName}:name:” created.`
                    : $localize`Account “${input.userName}:name:” saved.`,
            );
            this.saved.emit(user);
        } catch (error) {
            const errors = fieldErrors(error);
            if (errors) this.errors.set(errors);
            else this.problem.set((error as Error).message);
        } finally {
            this.saving.set(false);
        }
    }

    /** Saves the storage limits changed; false when one isn't valid (the sheet stays open on its message). */
    private async saveQuotas(): Promise<boolean> {
        let valid = true;
        for (const quota of this.quotas()) valid = (await quota.save()) && valid;
        return valid;
    }

    private userDraft(user: UserInfo): AccountDraft {
        const managed = new Set(this.spaces().map((s) => s.id));
        const here = user.groups.filter((m) => managed.has(m.tenantId));
        const elsewhere = user.groups.filter((m) => !managed.has(m.tenantId));
        return {
            id: user.id,
            userName: user.userName,
            displayName: user.displayName ?? '',
            password: '',
            email: user.email ?? '',
            // Someone else's account chooses its own password; one's own doesn't need to.
            askPasswordChange: user.id !== this.config.user()?.id,
            passwordChangeAsked: Boolean(user.passwordChangeAsked),
            hasAddress: Boolean(user.email && user.emailConfirmed),
            kind: user.kind ?? 'user',
            isServerAdmin: user.isServerAdmin,
            disabled: user.disabled,
            unlock: false,
            local: (user.source ?? 'local') === 'local',
            lockedOut: user.lockedOut ?? false,
            spaceIds: [...new Set(here.map((m) => m.tenantId))],
            groupIds: new Set(here.map((m) => m.groupId)),
            otherGroupIds: elsewhere.map((m) => m.groupId),
            otherSpaces: new Set(elsewhere.map((m) => m.tenantId)).size,
        };
    }

    /** A new account, in `space`'s Users group when given; it chooses its own password. */
    private newDraft(space: number | null): AccountDraft {
        const start = space !== null ? this.usersGroup(space) : undefined;
        return {
            id: null,
            userName: '',
            displayName: '',
            password: '',
            email: '',
            askPasswordChange: true,
            passwordChangeAsked: false,
            hasAddress: false,
            kind: 'user',
            isServerAdmin: false,
            disabled: false,
            unlock: false,
            local: true,
            lockedOut: false,
            spaceIds: space !== null ? [space] : [],
            groupIds: new Set(start ? [start.id] : []),
            otherGroupIds: [],
            otherSpaces: 0,
        };
    }

    private usersGroup(space: number): GroupInfo | undefined {
        const groups = this.groupsOf(space);
        return groups.find((group) => group.builtIn === 'users') ?? groups.find((group) => group.builtIn !== 'guests');
    }
}
