import { FileContentRoutes } from './api-file-content';
import { withQuery } from './api-query';
import {
    FolderAccessReport,
    FolderRuleView,
    GroupInfo,
    RightsCatalog,
    TenantDetails,
    UserInfo,
} from '../access/access.models';
import type { ShareLinkPage } from '../account/my-share-links.component';
import type { SessionRow } from '../account/sessions.component';
import type { NewSignIn } from '../account/new-sign-ins';
import type { SecondStepSetup, SecondStepStatus } from '../account/second-step.component';
import type { OwnEmailStatus } from '../account/own-email.component';
import { FolderRuleChange, GroupInput, SessionInfo, TenantAccess, TenantInput, UserInput } from './access.models';
import { AccessTokenDraft, AccessTokenInfo, CreatedAccessToken } from './access-token.models';
import { FolderPicker } from './models';

/**
 * The routes of access (a base of `Api`): accounts, their sessions and second steps, groups, folder rules, access
 * tokens and spaces.
 */
export abstract class AccessRoutes extends FileContentRoutes {
    /* Accounts, groups and rights; `tenant`: another space than the session's (server administrators manage all). */
    rights = (tenant?: number | null) => this.get<RightsCatalog>('access/rights', { tenant });
    /** `all`: every account of the server (server administrators), else those of the space. */
    users = (all = false, tenant?: number | null) => this.get<UserInfo[]>('access/users', { all, tenant });
    createUser = (user: UserInput) => this.post<UserInfo>('access/users', user);
    updateUser = (id: number, user: UserInput) => this.put<UserInfo>(`access/users/${id}`, user);
    deleteUser = (id: number) => this.delete<void>(`access/users/${id}`);
    /** The links the account gave to external players that still work (`before`: the previous page's `next`). */
    ownShareLinks = (before: number | null) =>
        this.get<ShareLinkPage>('me/share-links', before === null ? {} : { before });
    revokeOwnShareLink = (id: number) => this.delete<void>(`me/share-links/${id}`);
    /** Revokes every link another account gave (its administrators); answers how many. */
    revokeAccountShareLinks = (id: number) => this.delete<number>(`access/users/${id}/share-links`);
    /** The signed-in account's sessions, the last used first. */
    ownSessions = () => this.get<SessionRow[]>('me/sessions');
    endOwnSession = (id: string) => this.delete<void>(`me/sessions/${id}`);
    /** The account's second step at sign-in (audit B3). */
    secondStepStatus = () => this.get<SecondStepStatus>('me/second-step');
    beginSecondStep = () => this.post<SecondStepSetup>('me/second-step', {});
    confirmSecondStep = (code: string) => this.post<{ recoveryCodes: string[] }>('me/second-step/confirm', { code });
    turnOffSecondStep = (password: string, code: string) => this.post<void>('me/second-step/off', { password, code });
    ownEmail = () => this.get<OwnEmailStatus>('me/email');
    /** Mails a code to a new address of the account, with its password typed again. */
    beginOwnEmail = (email: string, password: string) => this.post<OwnEmailStatus>('me/email', { email, password });
    confirmOwnEmail = (code: string) => this.post<OwnEmailStatus>('me/email/confirm', { code });
    removeOwnEmail = (password: string) => this.delete<OwnEmailStatus>('me/email', { password });
    /** Finishes a sign-in whose password was right with the second step's code (the ticket of its answer). */
    completeSecondStep = (ticket: string, code: string) =>
        this.post<SessionInfo>('session/second-step', { ticket, code }, undefined, false);
    /** Turns another account's second step off (its administrators: a lost phone). */
    /** A reset code mailed to the account (`byMail`), or made to hand over (answered once). */
    resetAccountPassword = (account: number, byMail: boolean) =>
        this.post<{ sent: boolean; code: string | null; expires: string | null }>(
            `access/users/${account}/password-reset`,
            { byMail },
        );
    /** Resets an account's second step; `askNew`: it sets up a new one at its next sign-in. */
    turnOffAccountSecondStep = (account: number, askNew = false) =>
        this.delete<void>(`access/users/${account}/second-step${askNew ? '?askNew=true' : ''}`);
    /** The account's recent sign-ins from addresses its other sessions never used. */
    newSignIns = () => this.get<NewSignIn[]>('me/sessions/new-sign-ins');
    /** Another account's sessions (its administrators). */
    accountSessions = (account: number) => this.get<SessionRow[]>(`access/users/${account}/sessions`);
    endAccountSession = (account: number, id: string) => this.delete<void>(`access/users/${account}/sessions/${id}`);
    /** Ends every session of another account (an administrator's action). */
    signOutAccount = (id: number) => this.post<void>(`access/users/${id}/sign-out`, {});
    /** `all`: the groups of every space (server administrators), else those of the space. */
    groups = (all = false, tenant?: number | null) => this.get<GroupInfo[]>('access/groups', { all, tenant });
    createGroup = (group: GroupInput, tenant?: number | null) =>
        this.post<GroupInfo>(withQuery('access/groups', { tenant }), group);
    updateGroup = (id: number, group: GroupInput, tenant?: number | null) =>
        this.put<GroupInfo>(withQuery(`access/groups/${id}`, { tenant }), group);
    deleteGroup = (id: number, tenant?: number | null) =>
        this.delete<void>(withQuery(`access/groups/${id}`, { tenant }));
    tenantAccess = () => this.get<TenantAccess>('access/tenant');
    /** The space's folder rules. */
    folderRules = (tenant?: number | null) => this.get<FolderRuleView[]>('access/folder-rules', { tenant });
    /** Sets (or with `level` null removes) a rule; answers every rule. `validateOnly`: its checks only (204). */
    setFolderRule = (change: FolderRuleChange, tenant?: number | null, validateOnly?: true) =>
        this.put<FolderRuleView[]>(withQuery('access/folder-rules', { tenant, validateOnly }), change);
    /** Moves the rules of a folder gone outside SFE to `to`; answers every rule. */
    repointFolderRules = (from: string, to: string, tenant?: number | null) =>
        this.post<FolderRuleView[]>(withQuery('access/folder-rules/repoint', { tenant }), { from, to });
    /** Who may see and change the folder `path`. */
    folderAccess = (path: string, tenant?: number | null) =>
        this.get<FolderAccessReport>('access/folder-access', { path, tenant });
    /** Every sub-folder of `path` in the space (for choosing where a rule goes). */
    spaceFolders = (path: string | null, tenant?: number | null) =>
        this.get<FolderPicker>('access/folders', { path, tenant });
    setGuestAccess = (guestAccess: boolean) => this.put<TenantAccess>('access/tenant/guest-access', { guestAccess });
    /** Personal access tokens: the account's own (`me/tokens`), everyone's for administrators (`access/tokens`). */
    myTokens = () => this.get<AccessTokenInfo[]>('me/tokens');
    createToken = (draft: AccessTokenDraft) => this.post<CreatedAccessToken>('me/tokens', draft);
    revokeToken = (id: number) => this.delete<void>(`me/tokens/${id}`);
    revokeAllTokens = () => this.post<{ revoked: number }>('me/tokens/revoke-all');
    allTokens = () => this.get<AccessTokenInfo[]>('access/tokens');
    revokeAnyToken = (id: number) => this.delete<void>(`access/tokens/${id}`);

    /** Every space (server administrators). */
    tenants = () => this.get<TenantDetails[]>('tenants');
    /** Where a space's library folder can be chosen: the allowed roots without `path`, else their sub-folders. */
    tenantFolders = (path: string | null) => this.get<FolderPicker>('tenants/folders', { path });
    createTenant = (tenant: TenantInput) => this.post<TenantDetails>('tenants', tenant);
    /** The checks of `createTenant` only: refused as it would be, nothing created (a wizard's steps). */
    checkTenant = (tenant: TenantInput) => this.post<void>('tenants?validateOnly=true', tenant);
    updateTenant = (id: number, tenant: TenantInput) => this.put<TenantDetails>(`tenants/${id}`, tenant);
    deleteTenant = (id: number) => this.delete<void>(`tenants/${id}`);
}
