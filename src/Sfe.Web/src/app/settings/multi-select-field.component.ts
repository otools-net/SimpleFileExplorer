import { ChangeDetectionStrategy, Component, computed, inject, input, OnInit, output, signal } from '@angular/core';
import { Api } from '../core/api/api.service';
import { checkedOf } from '../shared/events';
import { SettingField } from './settings-schema';

export type MultiSelectField = Extract<SettingField, { type: 'multi-select' }>;

/** Words compared as the server saves them (trimmed, lower case). */
const word = (value: string) => value.trim().toLowerCase();

/**
 * A `multi-select` setting: one checkbox per option, its value the words ticked, one per line (as a `list`'s). The
 * kinds of connections (`connectionKinds`) come from `GET connections/providers`; a saved word the options don't have
 * (a kind this server no longer knows) is shown ticked and flagged, kept until unticked: never dropped by a save.
 */
@Component({
    selector: 'sfe-multi-select-field',
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './multi-select-field.component.html',
})
export class MultiSelectFieldComponent implements OnInit {
    private readonly api = inject(Api);

    readonly field = input.required<MultiSelectField>();
    /** The words picked, one per line. */
    readonly value = input.required<string>();
    readonly disabled = input(false);
    /** The first box's id, for the field's label. */
    readonly id = input.required<string>();
    readonly describedBy = input<string | null>(null);
    readonly changed = output<string>();

    private readonly loaded = signal<[string, string][] | null>(null);
    protected readonly failed = signal(false);
    protected readonly checkedOf = checkedOf;

    protected readonly picked = computed(() => this.value().split('\n').map(word).filter(Boolean));
    /** Until the kinds are listed (or when they can't be), the words picked, as they are. */
    protected readonly options = computed((): [string, string][] => {
        const options = this.field().options;
        if (typeof options !== 'string') return options;
        return this.loaded() ?? this.picked().map((picked) => [picked, picked]);
    });
    /** Saved words the options don't have: only once the options are known. */
    protected readonly unknowns = computed(() => {
        if (typeof this.field().options === 'string' && this.loaded() === null) return [];
        const known = new Set(this.options().map((option) => word(option[0])));
        return this.picked().filter((picked) => !known.has(picked));
    });

    ngOnInit(): void {
        if (this.field().options !== 'connectionKinds') return;
        this.api.connectionProviders().then(
            (kinds) => this.loaded.set(kinds.map((kind) => [kind.kind, kind.name])),
            () => this.failed.set(true),
        );
    }

    protected has(option: string): boolean {
        return this.picked().includes(word(option));
    }

    protected toggle(option: string, on: boolean): void {
        const others = this.picked().filter((picked) => picked !== word(option));
        this.changed.emit((on ? [...others, word(option)] : others).join('\n'));
    }

    /** "All": unticks every other box; it can't be unticked itself (tick one of the others instead). */
    protected pickAll(event: Event): void {
        if (checkedOf(event)) this.changed.emit('');
        else (event.target as HTMLInputElement).checked = true;
    }
}
