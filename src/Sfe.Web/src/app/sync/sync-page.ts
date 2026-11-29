import type { AdminSubpage } from '../admin/admin-sections';
import { Rights } from '../core/rights';

/** Background tasks › Sync jobs: the space's saved sync jobs (`SyncJobsComponent`). */
export const SYNC_JOBS_PAGE: AdminSubpage = {
    id: 'sync',
    title: $localize`Sync jobs`,
    description: $localize`Folders copied to another place, or mirrored there: save, try and run them.`,
    rights: [Rights.manageSync],
};
