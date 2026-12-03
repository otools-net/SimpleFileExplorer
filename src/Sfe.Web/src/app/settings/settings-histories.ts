import { inject } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { SearchHistory } from '../library/search-history.service';
import { SidebarService } from '../library/sidebar/sidebar.service';
import { tagHistoryTexts } from './tag-history-texts';

/** The history lists the settings page clears (after asking): the tags', and the searches of this browser. */
export class SettingsHistories {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);
    private readonly sidebar = inject(SidebarService);
    private readonly searchHistory = inject(SearchHistory);

    /** `sidebarSearched`: the sidebar shows the tags last searched too (the question names them then). */
    async clearTagHistory(sidebarSearched: boolean): Promise<void> {
        if (!confirm(tagHistoryTexts(sidebarSearched).question)) return;
        try {
            await this.api.clearTagHistory();
            this.sidebar.refresh();
            this.toasts.show($localize`Tag history cleared.`);
        } catch (error) {
            this.toasts.error($localize`Could not clear the tag history: ${(error as Error).message}:reason:`);
        }
    }

    /** Kept by the browser, so nothing is asked of the server. */
    clearSearchHistory(): void {
        if (!confirm($localize`Forget the searches made in this browser? The search box stops suggesting them.`))
            return;
        this.searchHistory.clear();
        this.toasts.show($localize`Search history cleared.`);
    }
}
