import {
    ChangeDetectionStrategy,
    Component,
    DestroyRef,
    inject,
    signal,
    viewChild,
    ViewEncapsulation,
} from '@angular/core';
import { Api } from '../core/api/api.service';
import { visibleInterval } from '../core/browser/visible-interval';
import { copyText } from '../core/copy-path.service';
import { ToastService } from '../core/feedback/toast.service';
import { formatDate } from '../core/format';
import { WebhookCreated, WebhookDelivery, WebhookEvent, WebhookView } from '../core/models/webhook.models';
import { IconComponent } from '../shared/icon.component';
import { WebhookEditorComponent } from './webhook-editor.component';
import { answerText, deliveryState, EVENT_NAMES, lastText, stateText } from './webhook-texts';

/** How often the messages shown are read again while some wait. */
const REFRESH_MS = 3000;

/** A secret to show once: the webhook's name and the secret. */
interface ShownSecret {
    name: string;
    secret: string;
}

/**
 * Background tasks › Webhooks: the space's webhooks (agents/docs/features/webhooks.md), each with its address, events,
 * state and last result; new, change, send a test, its last messages, a new secret, remove. A secret is shown once,
 * right after it is made, and forgotten when the page closes.
 */
@Component({
    selector: 'sfe-webhooks',
    imports: [IconComponent, WebhookEditorComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'webhooks-page' },
    templateUrl: './webhooks.component.html',
    styleUrl: '../../styles/webhooks.css',
    encapsulation: ViewEncapsulation.None,
})
export class WebhooksComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);

    protected readonly editor = viewChild.required(WebhookEditorComponent);

    protected readonly hooks = signal<WebhookView[]>([]);
    protected readonly events = signal<WebhookEvent[]>([]);
    protected readonly plainHttp = signal(false);
    protected readonly loaded = signal(false);
    protected readonly error = signal<string | null>(null);
    protected readonly secret = signal<ShownSecret | null>(null);
    /** The webhook whose last messages are shown, and those messages. */
    protected readonly opened = signal<number | null>(null);
    protected readonly deliveries = signal<WebhookDelivery[]>([]);

    protected readonly eventNames = EVENT_NAMES;
    protected readonly stateText = stateText;
    protected readonly lastText = lastText;
    protected readonly deliveryState = deliveryState;
    protected readonly answerText = answerText;
    protected readonly formatDate = formatDate;

    constructor() {
        void this.load();
        const stop = visibleInterval(() => {
            if (this.deliveries().some((d) => d.state === 'waiting')) void this.refresh();
        }, REFRESH_MS);
        inject(DestroyRef).onDestroy(() => {
            stop();
            this.secret.set(null);
        });
    }

    protected async load(): Promise<void> {
        try {
            const list = await this.api.webhooks();
            this.hooks.set(list.webhooks);
            this.events.set(list.events);
            this.plainHttp.set(list.plainHttp);
            this.error.set(null);
        } catch (error) {
            this.error.set($localize`Could not load the webhooks: ${(error as Error).message}:reason:`);
        } finally {
            this.loaded.set(true);
        }
    }

    protected eventList(hook: WebhookView): string {
        return hook.events.map((event) => this.eventNames[event]).join(', ');
    }

    protected async created(created: WebhookCreated): Promise<void> {
        this.secret.set({ name: created.webhook.name, secret: created.secret });
        await this.load();
    }

    protected async test(hook: WebhookView): Promise<void> {
        try {
            await this.api.testWebhook(hook.id);
            this.toasts.show($localize`Test message to “${hook.name}:webhook:” queued.`);
            await this.show(hook.id);
        } catch (error) {
            this.toasts.error($localize`Could not send the test message: ${(error as Error).message}:reason:`);
        }
    }

    /** Shows the webhook's last messages, or hides them when they are shown. */
    protected async toggleDeliveries(hook: WebhookView): Promise<void> {
        if (this.opened() === hook.id) {
            this.opened.set(null);
            return;
        }
        await this.show(hook.id);
    }

    protected async renew(hook: WebhookView): Promise<void> {
        const name = hook.name;
        const question = $localize`Make a new secret for “${name}:webhook:”? The old secret stops working at once, so \
the receiver must get the new one.`;
        if (!confirm(question)) return;
        try {
            const { secret } = await this.api.renewWebhookSecret(hook.id);
            this.secret.set({ name: hook.name, secret });
        } catch (error) {
            this.toasts.error($localize`Could not make a new secret: ${(error as Error).message}:reason:`);
        }
    }

    protected async remove(hook: WebhookView): Promise<void> {
        const question = $localize`Delete the webhook “${hook.name}:webhook:”? SFE stops calling its address.`;
        if (!confirm(question)) return;
        try {
            await this.api.deleteWebhook(hook.id);
            this.toasts.success($localize`Webhook “${hook.name}:webhook:” deleted.`);
        } catch (error) {
            this.toasts.error($localize`Could not delete “${hook.name}:webhook:”: ${(error as Error).message}:reason:`);
        }
        await this.load();
    }

    protected async copySecret(): Promise<void> {
        const shown = this.secret();
        if (!shown) return;
        try {
            await copyText(shown.secret);
            this.toasts.show($localize`Secret copied.`);
        } catch {
            this.toasts.error($localize`Could not copy the secret. Select it and copy it by hand.`);
        }
    }

    protected selectAll(event: Event): void {
        (event.target as HTMLInputElement).select();
    }

    private async show(id: number): Promise<void> {
        this.opened.set(id);
        await this.refresh();
    }

    /** The messages of the webhook shown read again, and the list with them (its last result changed). */
    private async refresh(): Promise<void> {
        const id = this.opened();
        if (id === null) return;
        try {
            this.deliveries.set(await this.api.webhookDeliveries(id));
            await this.load();
        } catch (error) {
            this.toasts.error($localize`Could not load the messages: ${(error as Error).message}:reason:`);
        }
    }
}
