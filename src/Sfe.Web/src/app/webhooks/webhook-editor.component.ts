import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { Api } from '../core/api/api.service';
import { WebhookCreated, WebhookEvent, WebhookInput, WebhookView } from '../core/models/webhook.models';
import { checkedOf, valueOf } from '../shared/events';
import { SheetComponent } from '../shared/sheet.component';
import { EVENT_HINTS, EVENT_NAMES } from './webhook-texts';

/**
 * A webhook made or changed, in a sheet: its name, the address SFE calls, the events it tells and whether it is on.
 * The server checks the address against its rules and says what is wrong; a new webhook's secret comes back to the
 * list, which shows it once.
 */
@Component({
    selector: 'sfe-webhook-editor',
    imports: [SheetComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './webhook-editor.component.html',
})
export class WebhookEditorComponent {
    private readonly api = inject(Api);

    protected readonly sheet = viewChild.required<SheetComponent>('sheet');

    /** The events that may be chosen, in the server's order. */
    readonly events = input<WebhookEvent[]>([]);
    /** Addresses may start with http://. */
    readonly plainHttp = input(false);

    /** A webhook made, with its secret. */
    readonly created = output<WebhookCreated>();
    /** A webhook changed. */
    readonly changed = output<WebhookView>();

    protected readonly id = signal<number | null>(null);
    protected readonly name = signal('');
    protected readonly url = signal('');
    protected readonly chosen = signal<ReadonlySet<WebhookEvent>>(new Set());
    protected readonly enabled = signal(true);
    protected readonly problem = signal<string | null>(null);
    protected readonly saving = signal(false);

    protected readonly eventNames = EVENT_NAMES;
    protected readonly eventHints = EVENT_HINTS;
    protected readonly valueOf = valueOf;
    protected readonly checkedOf = checkedOf;

    protected readonly heading = computed(() =>
        this.id() === null ? $localize`New webhook` : $localize`Change the webhook`,
    );
    protected readonly ready = computed(() => this.url().trim().length > 0 && this.chosen().size > 0);

    /** Opens the sheet on `hook`, or on a new webhook (every event chosen, turned on). */
    open(hook: WebhookView | null = null): void {
        this.id.set(hook?.id ?? null);
        this.name.set(hook?.name ?? '');
        this.url.set(hook?.url ?? '');
        this.chosen.set(new Set(hook?.events ?? this.events()));
        this.enabled.set(hook?.enabled ?? true);
        this.problem.set(null);
        this.sheet().open();
    }

    protected toggle(event: WebhookEvent, on: boolean): void {
        this.chosen.update((chosen) => {
            const next = new Set(chosen);
            if (on) next.add(event);
            else next.delete(event);
            return next;
        });
    }

    protected async save(event?: Event): Promise<void> {
        event?.preventDefault();
        if (this.saving() || !this.ready()) return;
        this.saving.set(true);
        this.problem.set(null);
        try {
            const id = this.id();
            if (id === null) this.created.emit(await this.api.createWebhook(this.input()));
            else this.changed.emit(await this.api.updateWebhook(id, this.input()));
            this.sheet().close();
        } catch (error) {
            this.problem.set((error as Error).message);
        } finally {
            this.saving.set(false);
        }
    }

    private input(): WebhookInput {
        return {
            name: this.name().trim() || null,
            url: this.url().trim(),
            events: this.events().filter((event) => this.chosen().has(event)),
            enabled: this.enabled(),
        };
    }
}
