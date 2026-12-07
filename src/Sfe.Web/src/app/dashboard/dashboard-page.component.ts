import { NgComponentOutlet } from '@angular/common';
import {
    ChangeDetectionStrategy,
    Component,
    computed,
    inject,
    OnInit,
    signal,
    Type,
    WritableSignal,
} from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { visibleSections } from '../admin/admin-sections';
import { redirected } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { Rights } from '../core/rights';
import { ThemeService } from '../core/browser/theme.service';
import { ToastService } from '../core/feedback/toast.service';
import { Popovers } from '../library/topbar/popovers.service';
import { NotificationsComponent } from '../notifications/notifications.component';
import { BusyDirective } from '../shared/busy.directive';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { IconComponent } from '../shared/icon.component';
import { arrangeLayout, DashboardLayout, formatLayout, keepUnseen, layoutIds, parseLayout } from './dashboard-layout';
import { DashboardLayoutSaves } from './dashboard-layout-saves';
import { addCard, moveInColumn, moveToNextColumn, removeCard } from './dashboard-moves';
import { DASHBOARD_WIDGETS, DashboardWidget } from './dashboard-widgets';
import { BrandMarkComponent } from '../core/branding/brand-mark.component';

/** A card of the page: its widget and, once its code has loaded, its content. */
interface Card {
    widget: DashboardWidget;
    content: WritableSignal<Type<unknown> | null>;
    /** Its code could not be fetched (the server was updated meanwhile). */
    failed: WritableSignal<boolean>;
    loading: boolean;
}

/**
 * `dashboard`: the start page unless the user chose another (`browse.startPage`, dashboard/start-page.ts). Cards
 * from the widget registry in the layout's fixed columns (one column on phones), each card's code loaded when it
 * first shows. **Arrange** moves, removes and adds cards, saved as the account's layout or the space's default
 * (`browse.dashboard`).
 */
@Component({
    selector: 'sfe-dashboard-page',
    imports: [
        NgComponentOutlet,
        RouterLink,
        IconComponent,
        NotificationsComponent,
        EmptyStateComponent,
        BusyDirective,
        BrandMarkComponent,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'dashboard-page', '(document:pointerdown)': 'closePopovers($event)' },
    templateUrl: './dashboard-page.component.html',
})
export class DashboardPageComponent implements OnInit {
    private readonly config = inject(ConfigService);
    private readonly theme = inject(ThemeService);
    private readonly title = inject(Title);
    private readonly popovers = inject(Popovers);
    private readonly saves = inject(DashboardLayoutSaves);
    private readonly toasts = inject(ToastService);

    /** Every card this session may be shown, by widget id. */
    private readonly cards = new Map<string, Card>();
    /** The layout in effect, as saved (with the ids this session is not shown). */
    private layout: DashboardLayout = parseLayout('');

    protected readonly problem = signal<string | null>(null);
    /** The ids shown, column by column; null until the configuration is loaded. */
    private readonly shown = signal<string[][] | null>(null);
    /** While arranging: the columns being made. */
    protected readonly draft = signal<string[][] | null>(null);
    protected readonly busy = signal(false);
    protected readonly libraryName = this.config.libraryName;

    protected readonly columns = computed(() =>
        (this.draft() ?? this.shown())?.map((column) => column.map((id) => this.card(id))),
    );
    protected readonly empty = computed(() => this.columns()?.every((column) => column.length === 0) ?? false);
    /** While arranging: the cards not on the dashboard, in the registry's order. */
    protected readonly missing = computed(() => {
        const placed = new Set(this.draft()?.flat() ?? []);
        return [...this.cards.values()].map((card) => card.widget).filter((widget) => !placed.has(widget.id));
    });
    protected readonly canSaveOwn = computed(
        () => Boolean(this.config.config()?.user) && this.config.can(Rights.ownPreferences),
    );
    protected readonly canSaveDefault = computed(
        () => Boolean(this.config.config()?.tenant) && this.config.can(Rights.interfaceSettings),
    );
    protected readonly adminVisible = computed(() => {
        const rights = this.config.rights();
        return visibleSections((any) => any.some((right) => rights.has(right))).length > 0;
    });

    async ngOnInit(): Promise<void> {
        try {
            const config = this.config.config() ?? (await this.config.load());
            this.theme.setDefault(config.theme);
        } catch (error) {
            if (!redirected(error)) this.problem.set((error as Error).message);
            return;
        }
        this.title.setTitle($localize`Dashboard – SFE`);
        const can = (right: string) => this.config.can(right);
        for (const widget of DASHBOARD_WIDGETS.filter((one) => one.shown(can, this.config.config()))) {
            this.cards.set(widget.id, { widget, content: signal(null), failed: signal(false), loading: false });
        }
        this.apply(this.config.config()?.dashboard);
    }

    /** A click outside the popovers (the notifications) and the buttons opening them closes them. */
    protected closePopovers(event: PointerEvent): void {
        if (!(event.target as Element).closest?.('.popover, [aria-expanded]')) this.popovers.close();
    }

    protected arrange(): void {
        const shown = this.shown();
        if (shown) this.draft.set(shown.map((column) => [...column]));
    }

    protected cancel(): void {
        this.draft.set(null);
    }

    protected move(id: string, delta: -1 | 1): void {
        this.changeDraft((columns) => moveInColumn(columns, id, delta));
    }

    protected moveAcross(id: string): void {
        this.changeDraft((columns) => moveToNextColumn(columns, id));
    }

    protected remove(id: string): void {
        this.changeDraft((columns) => removeCard(columns, id));
    }

    protected add(id: string): void {
        this.changeDraft((columns) => addCard(columns, id));
        void this.loadCard(this.card(id));
    }

    protected save(): Promise<void> {
        return this.run((layout) => this.saves.saveOwn(layout), $localize`Your dashboard is saved.`);
    }

    protected saveDefault(): Promise<void> {
        return this.run(
            (layout) => this.saves.saveDefault(layout, this.canSaveOwn()),
            $localize`The space's dashboard is saved: accounts without a layout of their own see it.`,
        );
    }

    protected forgetOwn(): Promise<void> {
        return this.run(() => this.saves.forgetOwn(), $localize`Your dashboard follows the space's again.`);
    }

    /** Saves the draft through `save` (which answers the layout then in effect) and shows it. */
    private async run(save: (layout: string) => Promise<string>, done: string): Promise<void> {
        const draft = this.draft();
        if (!draft) return;
        const seen = new Set(this.cards.keys());
        const layout = formatLayout(keepUnseen(draft, this.layout, seen));
        this.busy.set(true);
        try {
            this.apply(await save(layout));
            this.toasts.success(done);
        } catch (error) {
            if (!redirected(error)) this.toasts.error((error as Error).message);
        } finally {
            this.busy.set(false);
        }
    }

    /** Shows `saved` (`browse.dashboard`), leaving Arrange. */
    private apply(saved: string | undefined): void {
        this.layout = parseLayout(saved);
        const can = (right: string) => this.config.can(right);
        const ids = layoutIds(arrangeLayout(this.layout, can, this.config.config()));
        this.draft.set(null);
        this.shown.set(ids);
        for (const id of ids.flat()) void this.loadCard(this.card(id));
    }

    /** Arrange's buttons change the draft, which is there while they show. */
    private changeDraft(change: (columns: string[][]) => string[][]): void {
        this.draft.update((columns) => columns && change(columns));
    }

    /** The card of a widget of the layout: `arrangeLayout` keeps only widgets this session is shown, as `cards`. */
    private card(id: string): Card {
        const card = this.cards.get(id);
        if (!card) throw new Error(`No card for the widget ${id}.`);
        return card;
    }

    private async loadCard(card: Card): Promise<void> {
        if (card.loading || card.content()) return;
        card.loading = true;
        card.failed.set(false);
        try {
            card.content.set(await card.widget.load());
        } catch {
            card.failed.set(true);
        } finally {
            card.loading = false;
        }
    }
}
