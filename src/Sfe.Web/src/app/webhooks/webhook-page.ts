import type { AdminSubpage } from '../admin/admin-section.models';
import { Rights } from '../core/rights';

/** Background tasks › Webhooks: the space's webhooks (`WebhooksComponent`). */
export const WEBHOOKS_PAGE: AdminSubpage = {
    id: 'webhooks',
    title: $localize`Webhooks`,
    description: $localize`Addresses that SFE calls when files are added, a scan ends or a task fails, so that other \
programs can act on it.`,
    rights: [Rights.manageWebhooks],
    words: $localize`:search words of the webhooks page:webhook notify notification Home Assistant ntfy Gotify n8n \
automation HTTP POST callback signature secret`,
};
