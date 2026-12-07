import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { visibleSections } from '../../admin/admin-sections';
import { addsToHomeScreen, installPrompt, promptInstall } from '../../core/browser/installed-app';
import { ConfigService } from '../../core/config.service';
import { Rights } from '../../core/rights';
import { helpLink } from '../../help/help-files';
import { modeName, modeSummary } from '../../core/server-modes';
import { SessionActions } from '../../core/session-actions';
import { UndoHistory } from '../../core/feedback/undo-history';
import { IconComponent } from '../../shared/icon.component';
import { ChangeFeed } from '../change-feed.service';
import { Dialogs } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { ScanService } from '../scan/scan.service';
import { Popovers } from './popovers.service';
import { ShortcutEntryDirective } from './shortcut-entry.directive';
import { TileSizeComponent } from '../items/tile-size.component';

/**
 * The entries of the ⋮ menu: who is signed in, the tiles' size (phones), Undo (the tab's latest action that can be
 * undone, as Ctrl+Z), scanning the folder browsed or taking it out of the index, the other spaces of the account,
 * full screen, a QR code of the page for a phone, installing SFE as an app, the administration page (settings, tags,
 * duplicates, background tasks, people...), signing out, the version and the server's mode. Each entry shows only with
 * its right. A line says how keep alive goes (a link for `settings.keepAlive`), another when the server doesn't
 * answer (`ChangeFeed.serverLost`). `MainMenuComponent` shows it in a `@defer` block: it and the administration's
 * sections it reads stay out of the first download (agents/docs/development/bundle-size.md).
 */
@Component({
    selector: '[sfeMainMenuList]',
    imports: [IconComponent, RouterLink, ShortcutEntryDirective, TileSizeComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './main-menu-list.component.html',
})
export class MainMenuListComponent {
    protected readonly popovers = inject(Popovers);
    protected readonly scan = inject(ScanService);
    private readonly dialogs = inject(Dialogs);
    private readonly configService = inject(ConfigService);
    private readonly session = inject(SessionActions);
    protected readonly undos = inject(UndoHistory);
    /** The folder browsed (not the library itself, nor a search) may be kept out of scans and previews. */
    private readonly store = inject(ListingStore);
    private readonly feed = inject(ChangeFeed);

    protected readonly config = this.configService.config;
    protected readonly user = this.configService.user;
    /** How keep alive goes (the change feed): a line in the menu; nothing when it is off. */
    protected readonly keepAlive = this.feed.keepAlive;
    /** The server doesn't answer (the change feed is lost): a line of its own, for everyone. */
    protected readonly serverLost = this.feed.serverLost;

    /** The grid views have tiles to size: the slider, on phones (in the top bar on wider screens). */
    protected readonly tileSized = computed(() => this.store.view() === 'grid' || this.store.timeline());
    protected readonly canScan = computed(() => this.configService.rights().has(Rights.scan));
    protected readonly canSearch = computed(() => this.configService.rights().has(Rights.browse));
    protected readonly canRemove = computed(() => this.configService.rights().has(Rights.removeFromIndex));
    protected readonly canSeeActivity = computed(() => this.configService.rights().has(Rights.viewActivity));
    /** The activity of the folder listed (and those inside it); of the whole space from a search or a connection. */
    protected readonly activityParams = computed(() => {
        const route = this.store.route();
        return { path: route.c == null && !this.store.searching() && route.path ? route.path : null };
    });
    protected readonly canExclude = computed(() => {
        const listing = this.store.listing();
        return (
            !!listing && !this.store.searching() && !!this.store.route().path && this.store.can(Rights.excludeFolders)
        );
    });
    protected readonly adminVisible = computed(() => {
        const rights = this.configService.rights();
        return visibleSections((any) => any.some((right) => rights.has(right))).length > 0;
    });
    /** The account line links to Administration › My account when signed in with one of its rights. */
    protected readonly accountVisible = computed(() => {
        const rights = this.configService.rights();
        return (
            !!this.user() &&
            visibleSections((any) => any.some((right) => rights.has(right))).some((section) => section.id === 'account')
        );
    });
    protected readonly otherTenants = computed(() => {
        const config = this.config();
        return config?.tenants.filter((tenant) => tenant.id !== config.tenant?.id) ?? [];
    });
    /** Once the listing dialogs' chunk has registered it. */
    protected readonly canPhoneLink = computed(() => Boolean(this.dialogs.phoneLink()));
    /** The browser offers to install SFE (Chromium); Safari on an iPhone or an iPad gets the help's steps instead. */
    protected readonly installOffered = computed(() => Boolean(installPrompt()));
    protected readonly addsToHomeScreen = addsToHomeScreen();
    protected readonly homeScreenHelp = helpLink('user-guide/phones.md', 'add-sfe-to-the-home-screen-of-an-iphone');
    protected readonly keepAliveText = computed(() =>
        this.keepAlive() === 'failing' ? $localize`Network folder not answering` : $localize`Network folder answering`,
    );
    protected readonly canSeeKeepAlive = computed(() => this.configService.rights().has(Rights.keepAliveSettings));
    protected readonly scanTitle = computed(() =>
        this.scan.running()
            ? $localize`A scan is in progress.`
            : $localize`Bring the index of this folder and its sub-folders up to date, for search (asks first).`,
    );
    protected readonly removeTitle = computed(() =>
        this.scan.running()
            ? $localize`A scan is in progress.`
            : $localize`Take this folder and its sub-folders out of the index; the files stay on the disk \
(asks first).`,
    );
    protected readonly versionTitle = computed(() => {
        const config = this.config();
        return config?.commit
            ? $localize`Version ${config.version}:version:, commit ${config.commit}:commit:`
            : $localize`Version ${config?.version}:version:`;
    });
    /** The server's mode (Local / External) after the version, what it means in its hint. */
    protected readonly mode = computed(() => {
        const mode = this.config()?.mode;
        return mode ? { id: mode, name: modeName(mode), summary: modeSummary(mode) } : null;
    });

    /** Undo's hint: what it does and its key, or why it can't be done here. */
    protected readonly undoTitle = computed(() => {
        const hint = this.undos.blocked() ?? this.undos.latest()?.hint ?? '';
        return $localize`${hint}:hint: Shortcut: Ctrl+Z.`;
    });

    protected readonly undo = () => this.undos.undoLatest();
    protected readonly startScan = () => this.scan.start();
    protected readonly removeFromIndex = () => this.dialogs.removeFromIndex()?.open();
    protected readonly excludeFolder = () => {
        const listing = this.store.listing();
        if (listing && 'exclusions' in listing) this.dialogs.folderExclusions()?.open(listing.path, listing.exclusions);
        else this.dialogs.folderExclusions()?.open(this.store.route().path, null);
    };
    protected readonly toggleFullscreen = () => {
        if (document.fullscreenElement) void document.exitFullscreen();
        else void document.documentElement.requestFullscreen?.();
    };
    protected readonly openPhoneLink = () => this.dialogs.phoneLink()?.open();
    protected readonly install = () => promptInstall();
    protected readonly signOut = () => this.session.signOut();

    /** Closes the menu, then runs the entry's action. */
    protected run(action: () => unknown): void {
        this.popovers.close();
        action();
    }

    /** Another space of the account: the page starts again there (its library, settings and tags are its own). */
    protected async switchTo(slug: string): Promise<void> {
        this.popovers.close();
        await this.session.switchTo(slug);
    }
}
