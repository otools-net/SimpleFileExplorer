/** The events a webhook may tell (agents/docs/features/webhooks.md). */
export type WebhookEvent = 'files.added' | 'scan.ended' | 'sync.ended' | 'task.failed';

/** A webhook of the space as the server lists it: never its secret. */
export interface WebhookView {
    id: number;
    name: string;
    url: string;
    events: WebhookEvent[];
    enabled: boolean;
    created: string;
    /** The account that made it; null once that account is deleted. */
    createdBy: string | null;
    /** When SFE turned it off after failed attempts; null when it didn't. */
    turnedOffByFailures: string | null;
    lastAttempt: string | null;
    lastStatus: number | null;
    lastError: string | null;
}

/** The space's webhooks and what may be chosen. */
export interface WebhookList {
    webhooks: WebhookView[];
    events: WebhookEvent[];
    /** Addresses may start with http:// (the server may call its own network). */
    plainHttp: boolean;
}

/** What a webhook is made or changed with. */
export interface WebhookInput {
    name: string | null;
    url: string;
    events: WebhookEvent[];
    enabled: boolean;
}

/** A webhook just made, with its secret: shown this once. */
export interface WebhookCreated {
    webhook: WebhookView;
    secret: string;
}

/** A message of a webhook. */
export interface WebhookDelivery {
    id: number;
    messageId: string;
    event: WebhookEvent | 'webhook.test';
    state: 'waiting' | 'delivered' | 'failed';
    created: string;
    attempts: number;
    nextAttempt: string | null;
    lastAttempt: string | null;
    status: number | null;
    durationMs: number | null;
    error: string | null;
}
