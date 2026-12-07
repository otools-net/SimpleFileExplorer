import { MaintenanceRoutes } from './api-maintenance';
import { API_BASE } from './api-requests';
import { params } from './api-query';
import { InstallationInput, InstallationSaved, SetupInfo } from '../../account/account.models';
import { BackupLink, MigrationInfo } from '../../migration/migration.models';
import { InstallationGrant, InstallationView, SessionInfo, SetupInput } from '../models/access.models';
import { FolderPicker } from '../models/models';
import { BrandingPicture, BrandingView } from '../branding/branding.models';

/**
 * The routes of the session (a base of `Api`): signing in and out, recovery, the setup, the installation and the
 * migration.
 */
export abstract class SessionRoutes extends MaintenanceRoutes {
    /** Who is signed in; works before signing in and before the setup (never redirects). */
    readonly session = () => this.get<SessionInfo>('session', {}, undefined, false);
    readonly signIn = (userName: string, password: string, remember: boolean) =>
        this.post<SessionInfo>('session/login', { userName, password, remember }, undefined, false);
    readonly signOut = () => this.post<SessionInfo>('session/logout', null, undefined, false);
    /** Browses `tenant` (a slug) as a visitor without an account. */
    readonly browseAsGuest = (tenant: string) => this.post<SessionInfo>('session/guest', { tenant }, undefined, false);
    /** Has the server show a one-time code for `userName` where it runs (console, recovery file); same for any name. */
    readonly requestRecovery = (userName: string) =>
        this.post<{ minutes: number }>('session/recovery', { userName }, undefined, false);
    /** A new password with the code: unlocks the account and signs it in. */
    readonly completeRecovery = (userName: string, code: string, password: string, remember: boolean) =>
        this.post<SessionInfo>('session/recovery/complete', { userName, code, password, remember }, undefined, false);
    /** Asks for a reset code by e-mail: the same answer for every name. */
    readonly requestPasswordReset = (userName: string) =>
        this.post<{ minutes: number }>('session/password-reset', { userName }, undefined, false);
    /** A new password with the code mailed: doesn't sign in (sign in next, the second step included). */
    readonly completePasswordReset = (userName: string, code: string, password: string) =>
        this.post<void>('session/password-reset/complete', { userName, code, password }, undefined, false);
    readonly switchTenant = (tenant: string) => this.post<SessionInfo>('session/tenant', { tenant }, undefined, false);
    readonly changePassword = (current: string, password: string) =>
        this.put<SessionInfo>('session/password', { current, password });
    /** Ends every other session of the signed-in account; this one is renewed. */
    readonly signOutEverywhere = () => this.post<SessionInfo>('session/sign-out-everywhere', {});
    /** The server's name, colour and pictures; works before signing in and before the setup (never redirects). */
    readonly branding = () => this.get<BrandingView>('branding', {}, undefined, false);
    /** Replaces the logo or the sign-in page's picture with `picture` (PNG, JPEG or WebP). */
    readonly setBrandingPicture = (kind: BrandingPicture, picture: Blob) =>
        this.put<BrandingView>(`branding/${kind}`, picture);
    readonly removeBrandingPicture = (kind: BrandingPicture) => this.delete<BrandingView>(`branding/${kind}`);
    readonly setupInfo = () => this.get<SetupInfo>('setup', {}, undefined, false);
    readonly completeSetup = (input: SetupInput) => this.post<SessionInfo>('setup', input, undefined, false);
    /** Checks the setup code; the token answered opens the other installation routes for an hour. */
    readonly checkInstallation = (code: string) =>
        this.post<InstallationGrant>('installation/check', { code }, undefined, false);
    readonly installation = (token: string) =>
        this.send(
            this.http.get<InstallationView>(API_BASE + 'installation', {
                headers: this.installationHeaders(token, false),
            }),
            undefined,
            false,
        );
    readonly saveInstallation = (token: string, input: InstallationInput) =>
        this.send(
            this.http.put<InstallationSaved>(API_BASE + 'installation', input, {
                headers: this.installationHeaders(token, true),
            }),
            undefined,
            false,
        );
    /** The folders of the server's disks (the drives and usual places for null). */
    readonly serverFolders = (token: string, path: string | null) =>
        this.send(
            this.http.get<FolderPicker>(API_BASE + 'installation/folders', {
                params: params({ path }),
                headers: this.installationHeaders(token, false),
            }),
            undefined,
            false,
        );
    /** Whether the install waits for its update to this version (works while everything else is closed). */
    /** With the setup code (once typed on the update page), the update's log and its error's reason; else neither. */
    readonly migrationInfo = (code = '') =>
        this.send(
            this.http.get<MigrationInfo>(API_BASE + 'migration', {
                headers: code ? this.headers(false).set('X-SFE-Setup-Code', code) : this.headers(false),
            }),
            undefined,
            false,
        );
    /** Starts the update (in the background: poll `migrationInfo`); rejects with the code's error. */
    readonly startMigration = (code: string) => this.post<MigrationInfo>('migration', { code }, undefined, false);
    /** Makes a backup before the update; the browser downloads it from the link answered, once. */
    readonly migrationBackup = (code: string) => this.post<BackupLink>('migration/backup', { code }, undefined, false);
}
