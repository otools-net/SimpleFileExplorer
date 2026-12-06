import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { ToastService } from '../../core/feedback/toast.service';
import { LibraryItem } from '../../core/models/models';
import { TagSummary } from '../../core/models/tag.models';
import { Rights } from '../../core/rights';
import { TagChipComponent } from '../../tags/tag-chip.component';
import { TagOption, TagPickerComponent } from '../../tags/tag-picker.component';
import { tagCreated } from '../../tags/tags';
import { ListingStore } from '../listing.store';

/**
 * The tags of the file in the details panel, changed in place: a chip's × takes a tag away, the box adds one (or
 * makes it, with the right to manage tags). The listing shows each change at once (`ListingStore.applyFileTags`), and
 * the panel reads the tags from the listing's item.
 */
@Component({
    selector: 'sfe-details-tags',
    imports: [TagChipComponent, TagPickerComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'details-tags' },
    template: `
        @let tags = item().tags ?? [];
        @if (tags.length) {
            <div class="tag-list">
                @for (tag of tags; track tag.id) {
                    <sfe-tag-chip [tag]="tag" [removable]="canAssign()" (remove)="remove($event)" />
                }
            </div>
        } @else if (!canAssign()) {
            <p class="muted" i18n>No tags.</p>
        }
        @if (canAssign()) {
            <sfe-tag-picker
                placeholder="Add a tag…"
                i18n-placeholder
                [allowCreate]="canManage()"
                [exclude]="excluded"
                [pick]="add"
            />
        }
    `,
})
export class DetailsTagsComponent {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);

    /** The file, as the listing has it. */
    readonly item = input.required<LibraryItem>();

    protected readonly canAssign = computed(() => this.config.can(Rights.assignTags));
    protected readonly canManage = computed(() => this.config.can(Rights.manageTags));

    protected readonly excluded = () => new Set((this.item().tags ?? []).map((tag) => tag.id));
    protected readonly add = async (option: TagOption) => {
        const tag = option.tag ? option.tag : await this.api.createTag({ name: option.create });
        if (option.create) this.toasts.show(tagCreated(tag.name));
        await this.change({ add: [tag.id] });
    };

    protected remove(tag: TagSummary): void {
        this.change({ remove: [tag.id] }).catch((error: Error) =>
            this.toasts.error($localize`Could not remove the tag “${tag.displayName}:tag:”: ${error.message}:reason:`),
        );
    }

    private async change(delta: { add?: number[]; remove?: number[] }): Promise<void> {
        const result = await this.api.changeFileTags({ paths: [this.item().path], ...delta });
        this.store.applyFileTags(result.files);
    }
}
