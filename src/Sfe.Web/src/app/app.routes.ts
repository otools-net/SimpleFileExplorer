import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { leaveAdminPage } from './admin/leave-admin-page';
import { LazyStyles } from './core/browser/lazy-styles';
import { connectionsLanding } from './connections/connections-landing';
import { startPage } from './dashboard/start-page';
import { LibraryPageComponent } from './library/library-page.component';
import { leaveViewer, leaveViewPage } from './library/viewer/leave-viewer';
import { leaveWizard } from './wizards/leave-wizard';

/**
 * The listing page at the root (its query string says what it lists), the dashboard, the administration page, the
 * video player alone, a file in its viewer (`view`: text...), the sign-in page, the setup page (the first
 * administrator) and the update page (after an upgrade). All are one level deep, so the relative <base href="./">
 * holds under a virtual directory. The pages other than the listing load when first opened: the listing doesn't
 * need them.
 */
export const routes: Routes = [
    // Its query changes ask too, as the viewer may hold unsaved changes.
    {
        path: '',
        component: LibraryPageComponent,
        // Opened at its address alone: the start page the user chose.
        canActivate: [startPage],
        canDeactivate: [leaveViewer],
        runGuardsAndResolvers: 'paramsOrQueryParamsChange',
    },
    {
        path: 'admin',
        loadComponent: () => import('./admin/admin-page.component').then((m) => m.AdminPageComponent),
        canDeactivate: [leaveAdminPage],
    },
    // Where the server sends the browser back after signing in at a provider: it opens the page of the connection.
    // The dashboard: the start page unless the user chose another (dashboard/start-page.ts).
    {
        path: 'dashboard',
        loadComponent: () => import('./dashboard/dashboard-page.component').then((m) => m.DashboardPageComponent),
    },
    // Library health: ready-made searches for what needs tidying, with their counts.
    {
        path: 'health',
        loadComponent: () => import('./health/health-page.component').then((m) => m.HealthPageComponent),
    },
    // The activity of the space, or of a folder and those below it (`?path=`).
    {
        path: 'activity',
        loadComponent: () => import('./activity/activity-page.component').then((m) => m.ActivityPageComponent),
    },
    { path: 'connections', canActivate: [connectionsLanding], children: [] },
    // Its earlier address, still in bookmarks.
    { path: 'config', redirectTo: 'admin' },
    {
        path: 'player',
        loadComponent: () => import('./player/player-page.component').then((m) => m.PlayerPageComponent),
    },
    // A file in its viewer, on a page of its own (text...): loaded when first opened.
    {
        path: 'view',
        loadComponent: () => import('./formats/view-page.component').then((m) => m.ViewPageComponent),
        canDeactivate: [leaveViewPage],
    },
    // A wizard (`?id=` names it, wizards/wizard-registry.ts): its code loads when opened.
    {
        path: 'wizard',
        loadComponent: () => import('./wizards/wizard-page.component').then((m) => m.WizardPageComponent),
        canDeactivate: [leaveWizard],
    },
    // The user documentation shipped with the app, in the reader's styles (linked before it shows).
    {
        path: 'help',
        canActivate: [
            () =>
                inject(LazyStyles)
                    .load('reader')
                    .then(() => true),
        ],
        loadComponent: () => import('./help/help-page.component').then((m) => m.HelpPageComponent),
    },
    // A share link (`share#<token>`), for people without an account: its own page and styles, outside the app.
    {
        path: 'share',
        canActivate: [
            () =>
                inject(LazyStyles)
                    .load('share')
                    .then(() => true),
        ],
        loadComponent: () => import('./share/share-page.component').then((m) => m.SharePageComponent),
    },
    { path: 'login', loadComponent: () => import('./account/login-page.component').then((m) => m.LoginPageComponent) },
    // The link of a reset message (`reset#u=…&c=…`): the sign-in page, its reset filled in.
    { path: 'reset', loadComponent: () => import('./account/login-page.component').then((m) => m.LoginPageComponent) },
    { path: 'setup', loadComponent: () => import('./account/setup-page.component').then((m) => m.SetupPageComponent) },
    // Files shared to SFE from another app on a phone (the installed app's share target): the folder, then the upload.
    {
        path: 'received',
        loadComponent: () => import('./files/received/received-page.component').then((m) => m.ReceivedPageComponent),
    },
    // The update of an install to this version: the only page working until it is done.
    {
        path: 'migration',
        loadComponent: () => import('./migration/migration-page.component').then((m) => m.MigrationPageComponent),
    },
    // A Local server opened from another computer: where to open it, and the way to External for its administrator.
    {
        path: 'second-step',
        loadComponent: () => import('./account/second-step-page.component').then((m) => m.SecondStepPageComponent),
    },
    // A new password an administrator asked for (403 `password-change-required`): nothing else answers until then.
    {
        path: 'password-change',
        loadComponent: () =>
            import('./account/password-change-page.component').then((m) => m.PasswordChangePageComponent),
    },
    {
        path: 'local-only',
        loadComponent: () => import('./account/local-only-page.component').then((m) => m.LocalOnlyPageComponent),
    },
    { path: '**', redirectTo: '' },
];
