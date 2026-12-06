import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { ListingStore } from '../listing.store';

/**
 * The viewer's buttons for the files of a stack (picture-stacks.md), one per file by its type (JPG, CR2, MOV): the
 * viewer steps over a stack once, and these show each of its files.
 */
@Component({
    selector: 'sfe-stack-parts',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'stack-parts', role: 'group', '[attr.aria-label]': 'label', '[hidden]': '!parts().length' },
    template: `@for (part of parts(); track part.path) {
        <button
            type="button"
            class="stack-part"
            translate="no"
            [attr.aria-pressed]="part.path === item()?.path"
            [title]="hint(part)"
            (click)="pick.emit(part)"
        >
            {{ typeOf(part) }}
        </button>
    }`,
})
export class StackPartsComponent {
    private readonly store = inject(ListingStore);

    /** The file shown. */
    readonly item = input.required<LibraryItem | null>();
    /** A file of the stack to show. */
    readonly pick = output<LibraryItem>();

    protected readonly label = $localize`Files of this stack`;
    /** The files of the stack of the file shown; none when it isn't in one. */
    protected readonly parts = computed(() => {
        const item = this.item();
        return (item && this.store.stacks.of(item.path)?.parts) || [];
    });

    protected hint(part: LibraryItem): string {
        return $localize`Show “${part.name}:name:”, one of the files of this stack.`;
    }

    protected typeOf(part: LibraryItem): string {
        const dot = part.name.lastIndexOf('.');
        return (dot > 0 ? part.name.slice(dot + 1) : part.name).toUpperCase();
    }
}
