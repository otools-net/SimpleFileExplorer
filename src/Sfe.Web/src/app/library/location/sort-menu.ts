import { computed, inject, Injectable } from '@angular/core';
import { MenuEntry, MenuTarget } from '../../menus/context-menu';
import { FolderOrderService } from '../folder-order/folder-order.service';
import { defaultSort, SEARCH_SORTS } from '../library-route';
import { SortField } from '../library.models';
import { ListingStore } from '../listing.store';

export const SORT_OPTIONS: [SortField, string][] = [
    ['name', $localize`:sort by:Name`],
    ['modified', $localize`:sort by:Date modified`],
    ['size', $localize`:sort by:Size`],
    ['type', $localize`:sort by:Type`],
    ['duration', $localize`:sort by:Duration`],
    ['resolution', $localize`:sort by:Resolution`],
    ['rating', $localize`:sort by:Rating`],
    ['taken', $localize`:sort by:Date taken`],
    ['artist', $localize`:sort by:Artist`],
    ['path', $localize`:sort by:Path`],
];

/** Each field's icon in the menu. */
const SORT_ICONS: Record<SortField, string> = {
    name: 'text',
    modified: 'clock',
    size: 'storage',
    type: 'file',
    duration: 'play',
    resolution: 'crop',
    rating: 'star',
    taken: 'camera',
    artist: 'audio',
    path: 'folder',
};

/**
 * The order of the listing as one button's menu (folder-order.md): the field, the direction and, for a folder of the
 * library, "Keep for this folder". A folder that keeps its own order changes it; the others change the address.
 */
@Injectable({ providedIn: 'root' })
export class SortMenu {
    private readonly store = inject(ListingStore);
    private readonly order = inject(FolderOrderService);

    /** The field's name, shown on the button. */
    readonly label = computed(() => SORT_OPTIONS.find(([field]) => field === this.store.sort())?.[1] ?? '');
    readonly kept = computed(() => this.order.available() && Boolean(this.order.kept()));

    target(): MenuTarget {
        return { kind: 'overflow', key: 'sort', name: $localize`Sort by`, entries: () => this.entries() };
    }

    entries(): MenuEntry[] {
        const sort = this.store.sort();
        const descending = this.store.descending();
        const fields: MenuEntry[] = SORT_OPTIONS.filter(
            ([field]) => !SEARCH_SORTS.has(field) || this.store.searching(),
        ).map(([field, label]) => ({
            id: `sort-${field}`,
            label,
            icon: SORT_ICONS[field],
            title: $localize`List the items by ${label}:field:.`,
            checked: field === sort,
            run: () => this.change(field, descending),
            group: 'field',
        }));
        const directions: MenuEntry[] = [
            {
                id: 'ascending',
                label: $localize`Ascending`,
                icon: 'up',
                title: $localize`List from A to Z, from the oldest or from the smallest.`,
                checked: !descending,
                run: () => this.change(sort, false),
                group: 'direction',
            },
            {
                id: 'descending',
                label: $localize`Descending`,
                icon: 'down',
                title: $localize`List from Z to A, from the newest or from the largest.`,
                checked: descending,
                run: () => this.change(sort, true),
                group: 'direction',
            },
        ];
        return [...fields, ...directions, ...this.keepEntry()];
    }

    /** Another order: the folder's own order when it keeps one, else the order of every folder (the address). */
    change(sort: SortField, descending: boolean): void {
        if (this.order.kept()) {
            void this.order.change(sort, descending);
            return;
        }
        const route = this.store.route();
        this.store.navigate({ sort: sort === defaultSort(route) ? '' : sort, desc: descending }, { replace: true });
    }

    /** Keep the order shown for this folder, or forget it; library folders, with the right. */
    private keepEntry(): MenuEntry[] {
        if (!this.order.available()) return [];
        const kept = this.kept();
        return [
            {
                id: 'keepOrder',
                label: $localize`Keep for this folder`,
                icon: 'bookmark',
                title: kept
                    ? $localize`This folder keeps its own order. Choose this again to list the folder in the order \
of the other folders.`
                    : $localize`Keep this order for this folder only. It stays when you list the other folders in \
another order.`,
                checked: kept,
                run: () => void (kept ? this.order.forget() : this.order.keep()),
                group: 'keep',
            },
        ];
    }
}
