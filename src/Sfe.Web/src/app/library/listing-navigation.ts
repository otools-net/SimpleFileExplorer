import { DestroyRef, inject, Injectable } from '@angular/core';
import { ActivatedRoute, NavigationEnd, NavigationStart, Router } from '@angular/router';
import { currentPosition } from './items/listing-position';
import { readRestoreState, readRoute, RestoreState } from './library-route';
import { ListingStore } from './listing.store';

/** Scrolling stopped this long (ms), the position is written into the history entry. */
const REMEMBER_DELAY = 250;

/** The listing page's history (LibraryPageComponent): its route read, each navigation loaded, its position kept. */
@Injectable()
export class ListingNavigation {
    private readonly store = inject(ListingStore);
    private readonly router = inject(Router);
    private readonly route = inject(ActivatedRoute);
    private readonly destroyRef = inject(DestroyRef);

    /** Watches the navigations, then reads the route the page opened on. */
    start(): void {
        this.watch();
        this.store.route.set(readRoute(this.route.snapshot.queryParamMap));
    }

    /**
     * The history entry of a listing remembers its scroll position and the amount of items loaded, written when
     * leaving it and when the scrolling stops, so that "back", "forward" and a reload restore them.
     */
    private watch(): void {
        let restore: RestoreState = {};
        let timer = 0;
        const subscription = this.router.events.subscribe((event) => {
            if (event instanceof NavigationStart) {
                clearTimeout(timer);
                if (event.navigationTrigger === 'popstate') {
                    restore = readRestoreState(event.restoredState);
                } else {
                    restore = {};
                    this.rememberPosition();
                }
            } else if (event instanceof NavigationEnd) {
                this.store.route.set(readRoute(this.router.routerState.snapshot.root.queryParamMap));
                void this.store.load(restore);
            }
        });
        // A reload (or a tab the browser closes and opens again) keeps the history entry: the position comes back
        // with `initialHistoryState`. It is written once the scrolling stops: Chrome ignores a `replaceState` made
        // while the page unloads for a reload.
        const scrolled = () => {
            clearTimeout(timer);
            timer = setTimeout(() => this.rememberPosition(), REMEMBER_DELAY);
        };
        const hidden = () => {
            if (document.visibilityState === 'hidden') this.rememberPosition();
        };
        window.addEventListener('scroll', scrolled, { passive: true });
        document.addEventListener('visibilitychange', hidden);
        this.destroyRef.onDestroy(() => {
            subscription.unsubscribe();
            clearTimeout(timer);
            window.removeEventListener('scroll', scrolled);
            document.removeEventListener('visibilitychange', hidden);
        });
    }

    private rememberPosition(): void {
        if (this.store.status() === 'ready')
            history.replaceState({ ...history.state, ...currentPosition(), loaded: this.store.items().length }, '');
    }
}
