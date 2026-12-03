import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { icu } from '../core/i18n/icu';
import { LibraryItem } from '../core/models/models';
import { TagSummary } from '../core/models/tag.models';
import { FileTagChange } from './tag.models';
import { ToastService } from '../core/feedback/toast.service';
import { Dialogs, registerDialog } from '../library/dialogs.service';
import { ListingStore } from '../library/listing.store';
import { SheetComponent } from '../shared/sheet.component';
import { TagChipComponent } from './tag-chip.component';
import { TagOption, TagPickerComponent } from './tag-picker.component';
import { tagCreated } from './tags';

interface TagCount {
    tag: TagSummary;
    count: number;
}

/**
 * The tags of several files: shows the tags they have (on all of them, or on some), and adds or removes tags on all
 * of them at once. The server takes `config.maxFilesPerTagChange` files per request: larger selections are sent in
 * parts.
 */
@Component({
    selector: 'sfe-files-tags',
    imports: [SheetComponent, TagChipComponent, TagPickerComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './files-tags.dialog.html',
})
export class FilesTagsDialog {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);
    protected readonly dialogs = inject(Dialogs);

    private readonly sheet = viewChild.required<SheetComponent>('sheet');
    private readonly picker = viewChild.required<TagPickerComponent>('picker');

    /** The selected files, with their tags kept up to date. */
    private readonly items = signal<LibraryItem[]>([]);
    protected readonly progress = signal(false);
    private busy = false;
    /** The connection the files are in (`config.place()` when opened); null for the library. */
    private connection: number | null = null;

    protected readonly subtitle = computed(() =>
        icu($localize`{count, plural, one {# file} other {# files}}`, { count: this.items().length }),
    );
    /** Each tag set on at least one of the files, with the number of files it is on; most common first. */
    private readonly counts = computed((): TagCount[] => {
        const byId = new Map<number, TagCount>();
        for (const item of this.items()) {
            for (const tag of item.tags ?? []) {
                const entry = byId.get(tag.id);
                if (entry) entry.count++;
                else byId.set(tag.id, { tag, count: 1 });
            }
        }
        return [...byId.values()].sort(
            (a, b) =>
                b.count - a.count ||
                a.tag.displayName.localeCompare(b.tag.displayName, undefined, { sensitivity: 'base' }),
        );
    });
    protected readonly onAll = computed(() => this.counts().filter((entry) => entry.count === this.items().length));
    protected readonly onSome = computed(() => this.counts().filter((entry) => entry.count < this.items().length));

    constructor() {
        registerDialog((dialogs) => dialogs.filesTags, this);
    }

    protected readonly excluded = () => new Set(this.onAll().map((entry) => entry.tag.id));

    /** The hint of a tag on some of the files: on how many, and what a click does. */
    protected someTitle(some: number): string {
        return icu(
            $localize`{count, plural, \
one {On {some} of # file. Click to add it to all of them.} \
other {On {some} of # files. Click to add it to all of them.}}`,
            { count: this.items().length, some: some.toLocaleString() },
        );
    }

    protected readonly add = async (option: TagOption) => {
        const tag = option.create ? await this.api.createTag({ name: option.create }) : option.tag!;
        if (option.create) this.toasts.show(tagCreated(tag.name));
        await this.change({ add: [tag.id] });
    };

    open(selected: LibraryItem[]): void {
        this.items.set(selected);
        this.connection = this.config.place()?.id ?? null;
        this.sheet().open();
        this.picker().focus();
    }

    protected addToAll(tag: TagSummary): void {
        this.change({ add: [tag.id] }).catch((error: Error) =>
            this.toasts.error($localize`Could not add the tag “${tag.displayName}:tag:”: ${error.message}:reason:`),
        );
    }

    protected remove(tag: TagSummary): void {
        const paths = this.items()
            .filter((item) => item.tags?.some((t) => t.id === tag.id))
            .map((item) => item.path);
        this.change({ remove: [tag.id] }, paths).catch((error: Error) =>
            this.toasts.error($localize`Could not remove the tag “${tag.displayName}:tag:”: ${error.message}:reason:`),
        );
    }

    protected async edit(tag: TagSummary): Promise<void> {
        // The store updates the listed items' tags when a tag is edited or deleted.
        await this.dialogs.tagEditor()?.open(tag.id);
        const listed = new Map(this.store.items().map((item) => [item.path, item]));
        this.items.update((items) => items.map((item) => listed.get(item.path) ?? item));
    }

    /**
     * Applies `delta` to `paths`, `maxFilesPerTagChange` files per request. When a request fails, the parts sent
     * before it stay applied (and shown).
     */
    private async change(
        delta: Omit<FileTagChange, 'paths'>,
        paths = this.items().map((item) => item.path),
    ): Promise<void> {
        if (this.busy) return;
        this.busy = true;
        const size = this.config.value.maxFilesPerTagChange || 1000;
        this.progress.set(paths.length > size);
        try {
            for (let start = 0; start < paths.length; start += size) {
                const part = { paths: paths.slice(start, start + size), ...delta };
                const result = await this.api.changeFileTags(part, this.connection);
                const byPath = new Map(result.files.map((file) => [file.path, file.tags]));
                this.items.update((items) =>
                    items.map((item) => (byPath.has(item.path) ? { ...item, tags: byPath.get(item.path) } : item)),
                );
                this.store.applyFileTags(result.files);
            }
        } finally {
            this.busy = false;
            this.progress.set(false);
        }
    }
}
