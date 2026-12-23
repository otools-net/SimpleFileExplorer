import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, viewChild } from '@angular/core';
import { icu } from '../core/i18n/icu';
import { ItemCommands } from '../files/commands/item-commands';
import { ItemCommandId, ItemMenuEntry, ItemScope } from '../files/commands/item-scope';
import { ContextMenu, MenuEntry } from '../menus/context-menu';
import { OverflowItemDirective, OverflowRowDirective } from '../menus/overflow-row';
import { IconComponent } from '../shared/icon.component';
import { ListingStore } from './listing.store';
import { DetailsPanel } from './details/details-panel.service';

/**
 * The bar at the bottom while files or folders are selected (selection-and-keys.md): an accent-coloured pill with their
 * count, the three most used actions by name (Download, Move to…, Delete), a "⋯" for the others (Select all, Tags,
 * Rename, Copy to…, Share, the favourites, quick links, collections, archives) and Clear. One line: on a narrow screen
 * the count shortens ("15 selected"), then the named actions go into the "⋯" from the right. The host is a full-width
 * strip at the bottom, the bar centred in it: the room the bar has is measured there (`overflowIn`).
 */
@Component({
    selector: 'sfe-selection-bar',
    imports: [IconComponent, OverflowRowDirective, OverflowItemDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'selection-dock',
        role: 'region',
        '[attr.aria-label]': 'label',
        '[hidden]': '!count()',
        // Beside the details panel: centred over the listing, clear of the panel.
        '[style.right.px]': 'details.shown() ? details.width() + 8 : null',
    },
    templateUrl: './selection-bar.component.html',
})
export class SelectionBarComponent {
    protected readonly store = inject(ListingStore);
    private readonly commands = inject(ItemCommands);
    protected readonly details = inject(DetailsPanel);
    private readonly contextMenu = inject(ContextMenu);
    private readonly row = viewChild.required(OverflowRowDirective);

    protected readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    protected readonly label = $localize`Selected items`;

    /** The named actions in the "⋯" menu once they left the bar: the same entries, without the menus' groups. */
    protected readonly more = {
        download: () => this.inMore('download'),
        moveTo: () => this.inMore('moveTo'),
        delete: () => this.inMore('delete'),
    };

    protected readonly count = computed(() => this.store.selection().size);
    private readonly selected = computed(() => this.store.selectedItems());
    protected readonly files = computed(() => this.selected().filter((item) => item.kind !== 'directory').length);
    private readonly folders = computed(() => this.selected().length - this.files());
    protected readonly loaded = computed(() => this.store.items().length);
    /** The count when the bar is narrow: "15 selected". */
    protected readonly shortCountText = computed(() =>
        icu($localize`{count, plural, other {# selected}}`, { count: this.count() }),
    );
    protected readonly countText = computed(() => {
        const [folders, files] = [this.folders(), this.files()];
        if (folders && files)
            return icu(
                $localize`{folders, plural, one {# folder} other {# folders}} and \
{files, plural, one {# file} other {# files}} selected`,
                { folders, files },
            );
        if (folders)
            return icu($localize`{folders, plural, one {# folder selected} other {# folders selected}}`, { folders });
        if (files) return icu($localize`{files, plural, one {# file selected} other {# files selected}}`, { files });
        return icu($localize`{count, plural, one {# item selected} other {# items selected}}`, { count: this.count() });
    });
    protected readonly allTitle = computed(() =>
        this.store.hasMore()
            ? icu(
                  $localize`{count, plural, \
one {Select the # item loaded so far (Ctrl+A). Scroll down to load more.} \
other {Select the # items loaded so far (Ctrl+A). Scroll down to load more.}}`,
                  { count: this.loaded() },
              )
            : $localize`Select every file and folder listed (Ctrl+A).`,
    );
    /** What the selection acts on (`ItemCommands`); null while nothing is selected. */
    private readonly scope = computed<ItemScope | null>(() => {
        const targets = this.selected();
        return targets.length ? { item: targets[0], targets } : null;
    });

    /**
     * The buttons, from the same commands as the menus: those the selection may use (no greyed out button: the bar
     * has little room); extracting is the dialog for one archive, each beside it for several; Tags only with files.
     */
    protected readonly actions = computed(() => ({
        quickLink: this.usable('quickLink'),
        favourite: this.usable('favourite'),
        collection: this.usable('collection'),
        collectionRemove: this.usable('collectionRemove'),
        rename: this.usable('rename'),
        delete: this.usable('delete'),
        moveTo: this.usable('moveTo'),
        copyTo: this.usable('copyTo'),
        extract: this.usable('extract') ?? this.usable('extractEach'),
        compress: this.usable('compress'),
        download: this.usable('download'),
        share: this.usable('share'),
        tags: this.files() ? this.usable('tags') : null,
    }));

    /**
     * The "⋯" menu: the named actions that left the bar, then Select all and the actions that have no button, those
     * the selection may use.
     */
    protected openMore(button: HTMLElement): void {
        const row = this.row().target();
        this.contextMenu.toggle({ ...row, entries: () => [...row.entries(), ...this.others()] }, button);
    }

    /** The actions only in the "⋯" menu, in the order of the item menu, each in its group (a line between them). */
    private others(): MenuEntry[] {
        const actions = this.actions();
        const selectAll: MenuEntry = {
            id: 'selectAll',
            label: $localize`Select all`,
            icon: 'check',
            title: this.allTitle(),
            disabled: this.count() >= this.loaded(),
            run: () => this.store.selectAll(),
            group: 'select',
        };
        const groups: [string, (ItemMenuEntry | null)[]][] = [
            ['organise', [actions.tags, actions.favourite, actions.quickLink, actions.collection]],
            ['place', [actions.rename, actions.copyTo, actions.share]],
            ['collection', [actions.collectionRemove]],
            ['archive', [actions.extract, actions.compress]],
        ];
        return [
            selectAll,
            ...groups.flatMap(([group, entries]) =>
                entries.flatMap((entry) => (entry ? [{ ...entry, group } as MenuEntry] : [])),
            ),
        ];
    }

    private usable(id: ItemCommandId): ItemMenuEntry | null {
        const scope = this.scope();
        const entry = scope && this.commands.entry(id, scope);
        return entry && !entry.disabled ? entry : null;
    }

    private inMore(action: keyof SelectionBarComponent['more']): MenuEntry {
        // The bar shows an action's button, so its entry here, only while the action is usable.
        // eslint-disable-next-line @typescript-eslint/no-non-null-assertion
        return { ...this.actions()[action]!, group: undefined };
    }
}
