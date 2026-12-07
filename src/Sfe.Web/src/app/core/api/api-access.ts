import { FileContentRoutes } from './api-file-content';
import { withQuery } from './api-query';
import {
    FolderAccessReport,
    FolderRuleView,
    GroupInfo,
    QuotaList,
    QuotaView,
    RightsCatalog,
    TenantDetails,
    UserInfo,
} from '../../access/access.models';
import type { ShareLinkPage } from '../../account/my-share-links.component';
import type { SessionRow } from '../../account/sessions.component';
import type { NewSignIn } from '../../account/new-sign-ins';
import type { SecondStepSetup, SecondStepStatus } from '../../account/second-step.component';
import type { OwnEmailStatus } from '../../account/own-email.component';
import type {
    OwnPasskeys,
    PasskeyCreationOptions,
    PasskeyCredentialJson,
    PasskeyInfo,
    PasskeyRequestOptions,
} from '../../account/passkeys/passkey.models';
import {
    FolderRuleChange,
    GroupInput,
    SessionInfo,
    TenantAccess,
    TenantInput,
    UserInput,
} from '../models/access.models';
import { AccessTokenDraft, AccessTokenInfo, CreatedAccessToken } from '../models/access-token.models';
import { FolderPicker } from '../models/models';

/**
 * The routes of access (a base of `Api`): accounts, their sessions and second steps, groups, folder rules, access
 * tokens and spaces.
 */
export abstract class AccessRoutes extends FileContentRoutes {
    /* Accounts, groups and rights; `tenant`: another space than the session's (server administrators manage all). */
    readonly rights = (tenant?: number | null) => this.get<RightsCatalog>('access/rights', { tenant });
    /** `all`: every account of the server (server administrators), else those of the space. */
    readonly users = (all = false, tenant?: number | null) => this.get<UserInfo[]>('access/users', { all, tenant });
    /* Storage limits of the home folders (agents/docs/features/quotas.md). */
    readonly quotas = (tenant?: number | null) => this.get<QuotaList>('access/quotas', { tenant });
    /** The space's default limit, in megabytes (null: none). */
    readonly setDefaultQuota = (megabytes: number | null, tenant?: number | null) =>
        this.put<QuotaList>(withQuery('access/quotas/default', { tenant }), { megabytes });
    /** An account's own limit: null follows the default, 0 is none. */
    readonly setQuota = (userId: number, limitMegabytes: number | null, tenant?: number | null) =>
        this.put<QuotaView>(withQuery(`access/quotas/${userId}`, { tenant }), { limitMegabytes });
    readonly countQuotas = (tenant?: number | null) =>
        this.post<void>(withQuery('access/quotas/count', { tenant }), {});
    readonly createUser = (user: UserInput) => this.post<UserInfo>('access/users', user);
    readonly updateUser = (id: number, user: UserInput) => this.put<UserInfo>(`access/users/${id}`, user);
    readonly deleteUser = (id: number) => this.delete<void>(`access/users/${id}`);
    /** The links the account gave to external players that still work (`before`: the previous page's `next`). */
    readonly ownShareLinks = (before: number | null) =>
        this.get<ShareLinkPage>('me/share-links', before === null ? {} : { before });
    readonly revokeOwnShareLink = (id: number) => this.delete<void>(`me/share-links/${id}`);
    /** Revokes every link another account gave (its administrators); answers how many. */
    readonly revokeAccountShareLinks = (id: number) => this.delete<number>(`access/users/${id}/share-links`);
    /** The signed-in account's sessions, the last used first. */
    readonly ownSessions = () => this.get<SessionRow[]>('me/sessions');
    readonly endOwnSession = (id: string) => this.delete<void>(`me/sessions/${id}`);
    /** The account's second step at sign-in (audit B3). */
    readonly secondStepStatus = () => this.get<SecondStepStatus>('me/second-step');
    readonly beginSecondStep = () => this.post<SecondStepSetup>('me/second-step', {});
    readonly confirmSecondStep = (code: string) =>
        this.post<{ recoveryCodes: string[] }>('me/second-step/confirm', { code });
    readonly turnOffSecondStep = (password: string, code: string) =>
        this.post<void>('me/second-step/off', { password, code });
    readonly ownEmail = () => this.get<OwnEmailStatus>('me/email');
    /** Mails a code to a new address of the account, with its password typed again. */
    readonly beginOwnEmail = (email: string, password: string) =>
        this.post<OwnEmailStatus>('me/email', { email, password });
    readonly confirmOwnEmail = (code: string) => this.post<OwnEmailStatus>('me/email/confirm', { code });
    readonly removeOwnEmail = (password: string) => this.delete<OwnEmailStatus>('me/email', { password });
    /** Finishes a sign-in whose password was right with the second step's code (the ticket of its answer). */
    readonly completeSecondStep = (ticket: string, code: string) =>
        this.post<SessionInfo>('session/second-step', { ticket, code }, undefined, false);
    /** The account's passkeys (`password`: typed again to add or remove one). */
    readonly ownPasskeys = () => this.get<OwnPasskeys>('me/passkeys');
    readonly passkeyCreation = (password: string) =>
        this.post<PasskeyCreationOptions>('me/passkeys/options', { password });
    readonly addPasskey = (name: string, credential: PasskeyCredentialJson) =>
        this.post<PasskeyInfo>('me/passkeys', { name, credential });
    readonly renamePasskey = (id: number, name: string) => this.put<void>(`me/passkeys/${id}`, { name });
    readonly removePasskey = (id: number, password: string) => this.delete<void>(`me/passkeys/${id}`, { password });
    /** A sign-in with a passkey: its challenge, then the browser's answer (no name, no password). */
    readonly passkeySignIn = () => this.post<PasskeyRequestOptions>('session/passkey/options', {}, undefined, false);
    readonly signInWithPasskey = (credential: PasskeyCredentialJson, remember: boolean) =>
        this.post<SessionInfo>('session/passkey', { credential, remember }, undefined, false);
    /** The second step with a passkey, after a right password (the ticket of its answer). */
    readonly passkeySecondStep = (ticket: string) =>
        this.post<PasskeyRequestOptions>('session/second-step/passkey/options', { ticket }, undefined, false);
    readonly completeSecondStepWithPasskey = (ticket: string, credential: PasskeyCredentialJson) =>
        this.post<SessionInfo>('session/second-step/passkey', { ticket, credential }, undefined, false);
    /** Turns another account's second step off (its administrators: a lost phone). */
    /** A reset code mailed to the account (`byMail`), or made to hand over (answered once). */
    readonly resetAccountPassword = (account: number, byMail: boolean) =>
        this.post<{ sent: boolean; code: string | null; expires: string | null }>(
            `access/users/${account}/password-reset`,
            { byMail },
        );
    /** Resets an account's second step; `askNew`: it sets up a new one at its next sign-in. */
    readonly turnOffAccountSecondStep = (account: number, askNew = false) =>
        this.delete<void>(`access/users/${account}/second-step${askNew ? '?askNew=true' : ''}`);
    /** The account's recent sign-ins from addresses its other sessions never used. */
    readonly newSignIns = () => this.get<NewSignIn[]>('me/sessions/new-sign-ins');
    /** Another account's sessions (its administrators). */
    readonly accountSessions = (account: number) => this.get<SessionRow[]>(`access/users/${account}/sessions`);
    readonly endAccountSession = (account: number, id: string) =>
        this.delete<void>(`access/users/${account}/sessions/${id}`);
    /** Ends every session of another account (an administrator's action). */
    readonly signOutAccount = (id: number) => this.post<void>(`access/users/${id}/sign-out`, {});
    /** `all`: the groups of every space (server administrators), else those of the space. */
    readonly groups = (all = false, tenant?: number | null) => this.get<GroupInfo[]>('access/groups', { all, tenant });
    readonly createGroup = (group: GroupInput, tenant?: number | null) =>
        this.post<GroupInfo>(withQuery('access/groups', { tenant }), group);
    readonly updateGroup = (id: number, group: GroupInput, tenant?: number | null) =>
        this.put<GroupInfo>(withQuery(`access/groups/${id}`, { tenant }), group);
    readonly deleteGroup = (id: number, tenant?: number | null) =>
        this.delete<void>(withQuery(`access/groups/${id}`, { tenant }));
    readonly tenantAccess = () => this.get<TenantAccess>('access/tenant');
    /** The space's folder rules. */
    readonly folderRules = (tenant?: number | null) => this.get<FolderRuleView[]>('access/folder-rules', { tenant });
    /** Sets (or with `level` null removes) a rule; answers every rule. `validateOnly`: its checks only (204). */
    readonly setFolderRule = (change: FolderRuleChange, tenant?: number | null, validateOnly?: true) =>
        this.put<FolderRuleView[]>(withQuery('access/folder-rules', { tenant, validateOnly }), change);
    /** Moves the rules of a folder gone outside SFE to `to`; answers every rule. */
    readonly repointFolderRules = (from: string, to: string, tenant?: number | null) =>
        this.post<FolderRuleView[]>(withQuery('access/folder-rules/repoint', { tenant }), { from, to });
    /** Who may see and change the folder `path`. */
    readonly folderAccess = (path: string, tenant?: number | null) =>
        this.get<FolderAccessReport>('access/folder-access', { path, tenant });
    /** Every sub-folder of `path` in the space (for choosing where a rule goes). */
    readonly spaceFolders = (path: string | null, tenant?: number | null) =>
        this.get<FolderPicker>('access/folders', { path, tenant });
    readonly setGuestAccess = (guestAccess: boolean) =>
        this.put<TenantAccess>('access/tenant/guest-access', { guestAccess });
    /** Personal access tokens: the account's own (`me/tokens`), everyone's for administrators (`access/tokens`). */
    readonly myTokens = () => this.get<AccessTokenInfo[]>('me/tokens');
    readonly createToken = (draft: AccessTokenDraft) => this.post<CreatedAccessToken>('me/tokens', draft);
    readonly revokeToken = (id: number) => this.delete<void>(`me/tokens/${id}`);
    readonly revokeAllTokens = () => this.post<{ revoked: number }>('me/tokens/revoke-all');
    readonly allTokens = () => this.get<AccessTokenInfo[]>('access/tokens');
    readonly revokeAnyToken = (id: number) => this.delete<void>(`access/tokens/${id}`);

    /** Every space (server administrators). */
    readonly tenants = () => this.get<TenantDetails[]>('tenants');
    /** Where a space's library folder can be chosen: the allowed roots without `path`, else their sub-folders. */
    readonly tenantFolders = (path: string | null) => this.get<FolderPicker>('tenants/folders', { path });
    readonly createTenant = (tenant: TenantInput) => this.post<TenantDetails>('tenants', tenant);
    /** The checks of `createTenant` only: refused as it would be, nothing created (a wizard's steps). */
    readonly checkTenant = (tenant: TenantInput) => this.post<void>('tenants?validateOnly=true', tenant);
    readonly updateTenant = (id: number, tenant: TenantInput) => this.put<TenantDetails>(`tenants/${id}`, tenant);
    readonly deleteTenant = (id: number) => this.delete<void>(`tenants/${id}`);
}
