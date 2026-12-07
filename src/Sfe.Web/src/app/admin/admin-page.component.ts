import { NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    ElementRef,
    inject,
    Injector,
    OnInit,
    signal,
    Type,
    untracked,
    viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { redirected } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { ThemeService } from '../core/browser/theme.service';
import { LogsSectionComponent } from '../logs/logs-section.component';
import { SettingsForm } from '../settings/settings-form.service';
import { settingFieldId } from '../settings/settings-keys';
import { SettingsPanelComponent } from '../settings/settings-panel.component';
import { SIMPLE_SETTINGS, TABS } from '../settings/settings-schema';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { ContextMenu, usePageMenu } from '../menus/context-menu';
import { IconComponent } from '../shared/icon.component';
import { TagEditorDialog } from '../tags/tag-editor.dialog';
import { TagListComponent } from '../tags/tag-list.component';
import { TasksSectionComponent } from '../tasks/tasks-section.component';
import { SyncJobsComponent } from '../sync/sync-jobs.component';
import { WebhooksComponent } from '../webhooks/webhooks.component';
import { GettingStartedComponent } from './getting-started/getting-started.component';
import { PhoneCardComponent } from './phone-card/phone-card.component';
import { TrackingSectionComponent } from '../tracking/tracking-section.component';
import { TrickplayActivityComponent } from '../trickplay/trickplay-activity.component';
import { ConnectionsSectionComponent } from '../connections/connections-section.component';
import { KeepAliveStatusComponent } from './keep-alive-status.component';
import { MailSetupComponent } from './mail/mail-setup.component';
import { BrandingSetupComponent } from './branding/branding-setup.component';
import { SingleSignOnSetupComponent } from './single-sign-on/single-sign-on-setup.component';
import { ProxySignInSetupComponent } from './proxy-sign-in/proxy-sign-in-setup.component';
import { AccountSectionComponent } from '../account/account-section.component';
import { AccessSectionComponent } from '../access/access-section.component';
import {
    ADMIN_SEARCH_LIMIT,
    AdminSearchResult,
    resultParams,
    resultsCount,
    searchAdmin,
    searchWords,
} from './admin-search';
import { AdminSearchResultsComponent } from './admin-search-results.component';
import { AdminSearchBoxComponent } from './admin-search-box.component';
import {
    ADMIN_SECTIONS,
    AdminSubpage,
    findSection,
    findSubpage,
    ADMIN_GROUP_TITLES,
    groupId,
    groupsOf,
    locateSettings,
    movedPage,
    visibleSections,
} from './admin-sections';
import { SystemSectionComponent } from './system-section.component';
import { SettingLevelsComponent } from './setting-levels.component';
import { AdminSavebarComponent } from './admin-savebar.component';
import { TrashSectionComponent } from '../files/deleting/trash-section.component';
import { UploadsSectionComponent } from '../files/uploads/uploads-section.component';
import { VideoStreamsComponent } from './video-streams.component';
import { NotificationsComponent } from '../notifications/notifications.component';
import { ExclusionsSectionComponent } from '../library/scan/exclusions-section.component';
import { adminHelpLink } from '../help/admin-help';
import { canOpenWizard, WIZARDS } from '../wizards/wizard-registry';
import { ChipInViewDirective } from './chip-in-view.directive';
import { AdminNavigation } from './admin-navigation';
import { BrandMarkComponent } from '../core/branding/brand-mark.component';

/** Phones: the sections are a list of their own instead of a sidebar (the breakpoint of styles/admin/phones.css). */
const PHONE = '(max-width: 760px)';

export { leaveAdminPage } from './leave-admin-page';
export { showChip } from './chip-in-view.directive';

/**
 * The administration page (`admin?section=&page=`): the sections of admin-sections.ts in a sidebar, the sub-pages of
 * the open section listed under it (on phones, where the sections are a list of their own, as chips above the
 * sub-page); breadcrumbs above the heading say where the page is. Without a section, it shows the sections as cards by
 * group (the overview; on phones, the list of sections), unless the session sees only one. A search box above the
 * sections finds sections, sub-pages and settings (admin-search.ts). The settings sub-pages share one form
 * (SettingsForm), saved from the bar at the bottom. Moving between sections and sub-pages replaces the history entry,
 * so that "back" returns to the listing page.
 */
@Component({
    selector: 'sfe-admin-page',
    imports: [
        ChipInViewDirective,
        RouterLink,
        NgTemplateOutlet,
        NgComponentOutlet,
        IconComponent,
        EmptyStateComponent,
        SettingsPanelComponent,
        TagListComponent,
        TagEditorDialog,
        TrackingSectionComponent,
        TasksSectionComponent,
        SyncJobsComponent,
        WebhooksComponent,
        TrickplayActivityComponent,
        KeepAliveStatusComponent,
        GettingStartedComponent,
        PhoneCardComponent,
        SystemSectionComponent,
        AccessSectionComponent,
        AccountSectionComponent,
        ConnectionsSectionComponent,
        LogsSectionComponent,
        VideoStreamsComponent,
        TrashSectionComponent,
        UploadsSectionComponent,
        ExclusionsSectionComponent,
        NotificationsComponent,
        SettingLevelsComponent,
        AdminSavebarComponent,
        AdminSearchResultsComponent,
        AdminSearchBoxComponent,
        BrandMarkComponent,
    ],
    providers: [SettingsForm],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'admin-page', '(window:beforeunload)': 'onBeforeUnload($event)' },
    templateUrl: './admin-page.component.html',
})
export class AdminPageComponent implements OnInit {
    protected readonly form = inject(SettingsForm);
    protected readonly config = inject(ConfigService);
    private readonly theme = inject(ThemeService);
    private readonly router = inject(Router);
    private readonly injector = inject(Injector);

    private readonly route = inject(ActivatedRoute);

    /** The panel under a settings tab that has routes of its own (status, secret, test), by the tab's id. */
    protected readonly setupPanels: Readonly<Record<string, Type<unknown>>> = {
        mail: MailSetupComponent,
        singleSignOn: SingleSignOnSetupComponent,
        proxySignIn: ProxySignInSetupComponent,
        branding: BrandingSetupComponent,
    };

    private readonly tracking = viewChild(TrackingSectionComponent);
    private readonly tasks = viewChild(TasksSectionComponent);
    private readonly tagList = viewChild(TagListComponent);

    private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    protected readonly ready = signal(false);
    protected readonly unreachable = signal<string | null>(null);
    private readonly params = toSignal(this.route.queryParamMap, { requireSync: true });
    /** The group the overview scrolls to (the breadcrumbs' group link). */
    private readonly fragment = toSignal(this.route.fragment, { requireSync: true });

    /**
     * On phones there is no room for the sidebar: the page without a section is the list of sections, and each section
     * is a page of its own, opened from it as a new history entry so that "back" (the browser's too) returns to it.
     */
    protected readonly phone = signal(false);
    protected readonly groupId = groupId;

    /** The search box's text, and what it finds among the sections the session sees. */
    protected readonly query = signal('');
    /** The setting picked among the results, brought into view once its sub-page shows it. */
    private readonly reveal = signal<string | null>(null);
    protected readonly nav = new AdminNavigation({
        phone: () => this.phone(),
        sectionList: () => this.sectionList(),
        section: () => this.section(),
        sections: () => this.sections(),
        params: () => this.params(),
    });

    /** The sections and sub-pages the session has rights for (all of them until the configuration is loaded). */
    private readonly sections = computed(() => {
        const visible = visibleSections((rights) => this.config.canAny(rights));
        return visible.length ? visible : ADMIN_SECTIONS;
    });
    protected readonly groups = computed(() => groupsOf(this.sections()));
    /** Nothing here for this session (a visitor without an account). */
    protected readonly empty = computed(() => visibleSections((rights) => this.config.canAny(rights)).length === 0);
    protected readonly section = computed(() => findSection(this.params().get('section'), this.sections()));
    protected readonly subpage = computed(() => findSubpage(this.section(), this.params().get('page')));
    /** The help about the sub-page shown (the "?" by its title). */
    protected readonly helpLink = computed(() => adminHelpLink(this.section().id, this.subpage().id) ?? 'help');
    protected readonly sectionList = computed(() => this.phone() && !this.params().has('section'));
    /** Phones show a section's sub-pages as chips, a tab list over the panel. */
    protected readonly subpageChips = computed(() => this.phone() && this.section().subpages.length > 1);
    /** Computers, without a section: the sections as cards, by group (a session seeing one section gets it instead). */
    protected readonly overview = computed(
        () => !this.phone() && !this.params().has('section') && this.sections().length > 1,
    );
    protected readonly backHint = computed(() =>
        this.phone() && !this.sectionList() ? $localize`Back to the sections` : $localize`Back to the library`,
    );
    /** The settings tab of settings-schema.ts on screen, if any. */
    protected readonly settingsShown = computed(() =>
        this.sectionList() || this.overview() ? undefined : this.subpage().settings,
    );
    protected readonly words = computed(() => searchWords(this.query()));
    protected readonly searching = computed(() => this.words().length > 0);
    private readonly wizards = computed(() =>
        WIZARDS.filter((w) => canOpenWizard(w, (right) => this.config.can(right), this.config.config()?.mode)),
    );
    private readonly results = computed(() => searchAdmin(this.query(), this.sections(), this.wizards()));
    protected readonly shownResults = computed(() => this.results().slice(0, ADMIN_SEARCH_LIMIT));
    protected readonly resultsCount = computed(() => resultsCount(this.results().length));

    protected readonly groupTitle = computed(() => ADMIN_GROUP_TITLES[this.section().group]);

    constructor() {
        // A right click on the page (not on a link, a field or a menu of its own): back, reload, its address.
        usePageMenu(inject(ContextMenu).pageTarget($localize`Administration`));
        const title = inject(Title);
        effect(() => {
            if (this.overview() || this.sectionList()) return title.setTitle($localize`Administration – SFE`);
            const section = this.section();
            title.setTitle(
                section.subpages.length > 1
                    ? $localize`${this.subpage().title}:page: – ${section.title}:section: – Administration – SFE`
                    : $localize`${section.title}:section: – Administration – SFE`,
            );
        });
        // The address of a sub-page that moved (a bookmark, history): replaced by where it is now.
        effect(() => {
            const params = this.params();
            const moved = movedPage(params.get('section'), params.get('page'));
            if (moved) untracked(() => void this.nav.go(moved.section, moved.page));
        });
        // The overview opens at its top, or at the group of the breadcrumbs' link.
        effect(() => {
            if (!this.overview()) return;
            const fragment = this.fragment();
            afterNextRender(
                () => {
                    const group = fragment && document.getElementById(fragment);
                    if (group) group.scrollIntoView({ block: 'start' });
                    else window.scrollTo({ top: 0 });
                },
                { injector: this.injector },
            );
        });
        const phoneQuery = matchMedia(PHONE);
        const onPhoneChange = () => this.phone.set(phoneQuery.matches);
        onPhoneChange();
        phoneQuery.addEventListener('change', onPhoneChange);
        inject(DestroyRef).onDestroy(() => phoneQuery.removeEventListener('change', onPhoneChange));
        // On phones a section (or the list) is a page of its own: it opens at its top.
        effect(() => {
            this.section();
            this.sectionList();
            if (untracked(this.phone)) window.scrollTo({ top: 0 });
        });
        // A setting picked in the search: once its sub-page and the settings are shown, it is scrolled to and focused.
        effect(() => {
            const key = this.reveal();
            if (key && this.form.loaded() && this.subpage().settings)
                afterNextRender(() => this.revealSetting(key), { injector: this.injector });
        });
        // The tag list loads once shown (it is created again with its section).
        effect(() => {
            const list = this.tagList();
            untracked(() => void list?.load());
        });
    }

    async ngOnInit(): Promise<void> {
        window.scrollTo({ top: 0 });
        try {
            this.theme.setDefault((this.config.config() ?? (await this.config.load())).theme);
        } catch (error) {
            if (!redirected(error)) this.unreachable.set((error as Error).message);
            return;
        }
        this.ready.set(true);
        // A user who may change no settings (My account only: its own form) asks nothing: the space's were refused
        // (403).
        if (this.form.levels().length) void this.form.load();
    }

    /** Some settings of `pages` need fixing. */
    protected faulty(pages: AdminSubpage[]): boolean {
        const faulty = this.form.faultyTabs();
        return pages.some((page) => page.settings && faulty.has(page.settings));
    }

    /** Some settings of `pages` are changed and not saved yet. */
    protected changed(pages: AdminSubpage[]): boolean {
        const changed = this.form.changedTabs();
        return pages.some((page) => page.settings && changed.has(page.settings));
    }

    protected badge(page: string): string {
        const badges: Record<string, string | undefined> = this.tracking()?.badges() ?? this.tasks()?.badges() ?? {};
        return badges[page] ?? '';
    }

    /** A result is opened: a setting is brought into view, in the full view when the simple one hides it. */
    protected found(result: AdminSearchResult): void {
        if (!result.setting) return;
        // As for an error on a hidden setting: shown without remembering the choice.
        if (!SIMPLE_SETTINGS.has(result.setting)) this.form.showAll.set(true);
        this.reveal.set(result.setting);
    }

    /** Enter in the search box opens the first result. */
    protected openFirstResult(): void {
        const first = this.results()[0];
        if (!first) return;
        this.found(first);
        void this.router.navigate([first.wizard ? '/wizard' : '/admin'], {
            queryParams: resultParams(first),
            state: this.nav.linkState(),
            replaceUrl: !this.phone() && !first.wizard,
        });
    }

    /** Arrow keys move between the chips (the WAI-ARIA tabs pattern); Tab goes into the panel. */
    protected onChipKey(event: KeyboardEvent): void {
        const ids = this.section().subpages.map((page) => page.id);
        const index = ids.indexOf(this.subpage().id);
        const target = (
            { ArrowLeft: index - 1, ArrowRight: index + 1, Home: 0, End: ids.length - 1 } as Record<string, number>
        )[event.key];
        if (target === undefined) return;
        event.preventDefault();
        this.nav.select(ids[(target + ids.length) % ids.length], { focus: true });
    }

    /**
     * Saves the settings of every sub-page. Errors show by their fields: when the settings shown have none, the first
     * sub-page with errors opens; the first error is brought into view.
     */
    protected async save(): Promise<void> {
        if ((await this.form.save()) !== 'invalid') return;
        const faulty = this.form.faultyTabs();
        const shown = this.settingsShown();
        if (faulty.size && !(shown && faulty.has(shown))) {
            const tab = TABS.find((each) => faulty.has(each.id));
            const first = tab && locateSettings(tab.id);
            if (first) await this.nav.go(first.section.id, first.subpage.id);
        }
        afterNextRender(
            () => {
                const first =
                    this.host.querySelector('.admin-panel .field-error')?.closest('.field, .check') ??
                    this.host.querySelector('.admin-panel .settings-group .form-error') ??
                    this.host.querySelector('.settings-summary');
                first?.scrollIntoView({ block: 'center' });
            },
            { injector: this.injector },
        );
    }

    protected onBeforeUnload(event: BeforeUnloadEvent): void {
        if (this.form.changed()) event.preventDefault();
    }

    /** False when the user would rather stay, to save the settings changed. */
    private canLeave(): boolean {
        return !this.form.changed() || confirm($localize`Leave without saving? The settings you changed are lost.`);
    }

    /** Scrolls to the field of the setting `key` and focuses it, once its sub-page shows it. */
    private revealSetting(key: string): void {
        const control = this.host.querySelector<HTMLElement>(`#${settingFieldId(key)}`);
        const field = control?.closest<HTMLElement>('.field, .setting-check');
        if (!control || !field || this.reveal() !== key) return;
        this.reveal.set(null);
        field.scrollIntoView({ block: 'center' });
        control.focus({ preventScroll: true });
        // Flashes, again when found again.
        field.classList.remove('setting-found');
        void field.offsetWidth;
        field.classList.add('setting-found');
        field.addEventListener('animationend', () => field.classList.remove('setting-found'), { once: true });
    }
}
