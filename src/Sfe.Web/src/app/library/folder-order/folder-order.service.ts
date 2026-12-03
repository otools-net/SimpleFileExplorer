import { inject, Injectable } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { ToastService } from '../../core/feedback/toast.service';
import { FolderOrder } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { SortField } from '../library.models';
import { ListingStore } from '../listing.store';

/** The sorts a folder can keep (by name for the others: a search's own, path, duration, resolution). */
function folderSort(sort: SortField): FolderOrder['field'] {
    return sort === 'modified' || sort === 'size' || sort === 'type' ? sort : 'name';
}

/**
 * The order the account keeps for the library folder listed (agents/docs/features/folder-order.md): kept from the
 * order shown (`keep`), changed while kept (`change`: the sort or its direction), forgotten (`forget`); each loads the
 * folder again in its order. The order of the other folders travels in the address, as before.
 */
@Injectable({ providedIn: 'root' })
export class FolderOrderService {
    private readonly api = inject(Api);
    private readonly store = inject(ListingStore);
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);

    /** The folder listed keeps an order of its own. */
    readonly kept = this.store.folderOrder;

    /** The account may keep one here: a library folder (not a search, not a connection), with the right. */
    available(): boolean {
        const route = this.store.route();
        return !route.q && !route.c && this.config.can(Rights.folderOrder) && this.store.status() === 'ready';
    }

    /** Keeps the order shown for this folder: it stays when other folders are listed in another order. */
    keep(): Promise<void> {
        const sort = this.store.sort();
        return this.save(folderSort(sort), this.store.descending());
    }

    /** The folder's own order, with another sort or direction. */
    change(sort: SortField, descending: boolean): Promise<void> {
        return this.save(folderSort(sort), descending);
    }

    /** Forgets the folder's own order: it is listed in the order the address says, as the others. */
    async forget(): Promise<void> {
        const path = this.store.route().path;
        try {
            await this.api.clearFolderOrder(path);
            await this.store.load();
        } catch (error) {
            this.toasts.error(
                $localize`Could not forget the order of this folder: ${(error as Error).message}:reason:`,
            );
        }
    }

    private async save(sort: FolderOrder['field'], descending: boolean): Promise<void> {
        const path = this.store.route().path;
        try {
            await this.api.setFolderOrder(path, sort, descending);
            await this.store.load();
        } catch (error) {
            this.toasts.error($localize`Could not keep the order of this folder: ${(error as Error).message}:reason:`);
        }
    }
}
