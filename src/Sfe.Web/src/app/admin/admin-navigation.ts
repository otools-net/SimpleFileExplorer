import { Location } from '@angular/common';
import { afterNextRender, computed, inject, Injector } from '@angular/core';
import { ParamMap, Router } from '@angular/router';
import { routeParams } from '../library/library-route';
import { ListingStore } from '../library/listing.store';
import { AdminSection, findSection } from './admin-sections';

/** History state of the entries of this page opened from the listing page: "back" returns there. */
const FROM_LIBRARY = 'sfeFromLibrary';
/** History state of a section opened from the list of sections (phones): "back" returns to the list. */
const FROM_LIST = 'sfeFromList';

/** What `AdminNavigation` reads of the administration page. */
export interface AdminPageState {
    phone(): boolean;
    /** The page shows the list of sections (phones, no section chosen). */
    sectionList(): boolean;
    section(): AdminSection;
    sections(): AdminSection[];
    params(): ParamMap;
}

/**
 * Where the administration page goes, and what "back" returns to: moving between sections and sub-pages replaces the
 * history entry, keeping where the page was opened from (the listing page; on phones, the list of sections). Made in
 * the page's injection context.
 */
export class AdminNavigation {
    private readonly router = inject(Router);
    private readonly location = inject(Location);
    private readonly store = inject(ListingStore);
    private readonly injector = inject(Injector);

    /** Opened from the listing page: kept in the entries this page replaces, so that "back" still returns there. */
    private readonly fromLibrary = Boolean(
        (this.location.getState() as Record<string, unknown> | null)?.[FROM_LIBRARY],
    );
    readonly historyState = { [FROM_LIBRARY]: this.fromLibrary };
    /** The state of the links of the page: from the list of sections, they return to it. */
    readonly linkState = computed(() =>
        this.page.sectionList() ? { ...this.historyState, [FROM_LIST]: true } : this.historyState,
    );

    constructor(private readonly page: AdminPageState) {}

    /** Shows the sub-page `page` of the current section. */
    select(page: string, { focus = false } = {}): void {
        void this.go(this.page.section().id, page).then(() => {
            if (focus)
                afterNextRender(() => document.getElementById(`admin-chip-${page}`)?.focus(), {
                    injector: this.injector,
                });
        });
    }

    go(section: string, page?: string): Promise<boolean> {
        return this.router.navigate(['/admin'], {
            queryParams: this.pageParams(findSection(section, this.page.sections()), page),
            replaceUrl: true,
            state: this.stayState(),
        });
    }

    /**
     * The address of a sub-page (none for the section's first one). The space a sub-page of Spaces & accounts is about
     * stays from one to the other.
     */
    pageParams(section: AdminSection, page?: string) {
        const shown = this.page.section().id;
        const space = section.id === 'access' && shown === 'access' ? this.page.params().get('space') : null;
        return { section: section.id, page: page && page !== section.subpages[0].id ? page : null, space };
    }

    /** The history state of an entry replacing this one: it still returns where this one did. */
    stayState(): Record<string, boolean> {
        return this.openedFromList() ? { ...this.historyState, [FROM_LIST]: true } : this.historyState;
    }

    /**
     * Back where the page was opened from (its scroll position and loaded items too), or to the library; on phones,
     * from a section to the list of sections.
     */
    back(): void {
        if (this.page.phone() && !this.page.sectionList()) {
            // A section on a phone: back to the list of sections, through history when it was opened from there.
            if (this.openedFromList()) history.back();
            else void this.router.navigate(['/admin'], { replaceUrl: true, state: this.historyState });
        } else if (this.fromLibrary) history.back();
        else void this.router.navigate(['/'], { queryParams: routeParams(this.store.route()) });
    }

    /** The entry shown is a section opened from the list of sections (phones). */
    private openedFromList(): boolean {
        return Boolean((this.location.getState() as Record<string, unknown> | null)?.[FROM_LIST]);
    }
}
