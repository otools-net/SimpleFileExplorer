import { computed, inject, Injectable, signal } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { readPreference, writePreference } from '../../core/browser/preferences';

const PREFERENCE = 'sfe.searchExplain';

/**
 * What the search box holds, as typed (the route only changes once the search runs), and whether its explanation
 * is open (remembered per browser). Apart from `SearchExplainComponent`, which is deferred: the search box and the
 * location bar read it in the first download.
 */
@Injectable({ providedIn: 'root' })
export class SearchBoxState {
    private readonly config = inject(ConfigService);

    readonly text = signal('');
    readonly explainOpen = signal(readPreference(PREFERENCE) === 'open');
    /** The explain button shows while the box has a query and the feature is on (`config.searchExplain`). */
    readonly canExplain = computed(() => Boolean(this.config.config()?.searchExplain && this.text().trim()));

    setExplainOpen(open: boolean): void {
        this.explainOpen.set(open);
        writePreference(PREFERENCE, open ? 'open' : 'closed');
    }
}
