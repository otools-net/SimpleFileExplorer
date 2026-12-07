import { formatDate } from '../core/format';
import { WebhookDelivery, WebhookEvent, WebhookView } from '../core/models/webhook.models';

/** The name of each event, as the page lists it. */
export const EVENT_NAMES: Readonly<Record<WebhookEvent | 'webhook.test', string>> = {
    'files.added': $localize`:webhook event:Files added`,
    'scan.ended': $localize`:webhook event:Scan ended`,
    'sync.ended': $localize`:webhook event:Sync of a connection ended`,
    'task.failed': $localize`:webhook event:Task failed`,
    'webhook.test': $localize`:webhook event:Test`,
};

/** What each event tells, under its name in the form. */
export const EVENT_HINTS: Readonly<Record<WebhookEvent, string>> = {
    'files.added': $localize`Files were uploaded, copied or found by a scan. Files that arrive together make one \
message, with their number and the paths of the first few.`,
    'scan.ended': $localize`A scan of the space ended, whether it finished, was cancelled or failed.`,
    'sync.ended': $localize`The index of a connection's files was brought up to date.`,
    'task.failed': $localize`A background task of the space failed.`,
};

/** How the webhook stands, in a few words for its badge. */
export function stateText(hook: WebhookView): string {
    if (hook.enabled) return $localize`:webhook state:On`;
    return hook.turnedOffByFailures
        ? $localize`:webhook state:Turned off after failures`
        : $localize`:webhook state:Off`;
}

/** What happened to the last message, in a sentence; null before the first. */
export function lastText(hook: WebhookView): string | null {
    if (!hook.lastAttempt) return null;
    const date = formatDate(hook.lastAttempt);
    return hook.lastError
        ? $localize`The last attempt, on ${date}:date:, failed. ${hook.lastError}:reason:`
        : $localize`The last message was delivered on ${date}:date:.`;
}

/** Where a message stands, as its line says it. */
export function deliveryState(delivery: WebhookDelivery): string {
    switch (delivery.state) {
        case 'delivered':
            return $localize`:webhook message state:Delivered`;
        case 'failed':
            return $localize`:webhook message state:Failed`;
        default:
            return delivery.nextAttempt
                ? $localize`:webhook message state:Waiting, next attempt ${formatDate(delivery.nextAttempt)}:date:`
                : $localize`:webhook message state:Waiting`;
    }
}

/** The answer and the time of a message's last attempt ("204, 120 ms"); empty before the first. */
export function answerText(delivery: WebhookDelivery): string {
    if (delivery.attempts === 0) return '';
    const status = delivery.status === null ? $localize`:no HTTP answer:no answer` : String(delivery.status);
    return delivery.durationMs === null ? status : `${status}, ${delivery.durationMs} ms`;
}
