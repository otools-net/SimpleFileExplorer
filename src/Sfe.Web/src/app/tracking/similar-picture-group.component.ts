import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal } from '@angular/core';
import { formatSize } from '../core/format';
import { icu } from '../core/i18n/icu';
import { isFileConflict, LibraryItem } from '../core/models/models';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { UndoHistory } from '../core/feedback/undo-history';
import { BusyDirective, whileBusy } from '../shared/busy.directive';
import { valueOf } from '../shared/events';
import { SimilarPictureApi } from './similar-picture-api';
import { morePictures } from './similar-picture-texts';
import { SimilarPicture, SimilarPictureGroup } from './tracking.models';
import { TrackingFileComponent } from './tracking-parts';
import { notPutBack, removedText } from './tracking-texts';

/**
 * A group of similar pictures, the reference first (the most pixels, then the biggest file). When the server allows it,
 * a picture can be removed: "Remove" opens a confirmation under it, where the picture that gets its tags is chosen. It
 * goes to the trash (Undo in the message that says so), or for good when the space deletes permanently.
 */
@Component({
    selector: 'section[sfeSimilarPictureGroup]',
    imports: [BusyDirective, TrackingFileComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'tracking-group' },
    templateUrl: './similar-picture-group.component.html',
})
export class SimilarPictureGroupComponent {
    private readonly api = inject(Api);
    private readonly pictureApi = inject(SimilarPictureApi);
    private readonly toasts = inject(ToastService);
    private readonly undos = inject(UndoHistory);

    readonly group = input.required<SimilarPictureGroup>({ alias: 'sfeSimilarPictureGroup' });
    readonly canRemove = input(false);
    readonly permanent = input(false);
    readonly openFolder = output<string>();

    private readonly removedPaths = signal<ReadonlySet<string>>(new Set());
    protected readonly confirming = signal<string | null>(null);
    protected readonly keep = signal('');
    protected readonly removing = signal(false);
    protected readonly valueOf = valueOf;
    protected readonly size = formatSize;
    private destroyed = false;

    protected readonly pictures = computed(() =>
        this.group().pictures.filter((picture) => !this.removedPaths().has(picture.file.path)),
    );
    private readonly count = computed(() => this.group().count - this.removedPaths().size);
    protected readonly countText = computed(() =>
        icu($localize`{count, plural, one {# picture} other {# pictures}}`, { count: this.count() }),
    );
    protected readonly hiddenText = computed(() => morePictures(this.count() - this.pictures().length));
    protected readonly hidden = computed(() => this.count() - this.pictures().length);
    protected readonly removeTitle = computed(() =>
        this.permanent()
            ? $localize`Delete this picture for good, keeping another one of the group (asks first).`
            : $localize`Move this picture to the trash, keeping another one of the group (asks first).`,
    );
    protected readonly confirmTitle = computed(() =>
        this.permanent()
            ? $localize`Delete this file from the disk now. It can't be put back.`
            : $localize`Move this file to the trash now. It can be put back from there.`,
    );

    constructor() {
        // An Undo can come after the panel was reloaded.
        inject(DestroyRef).onDestroy(() => (this.destroyed = true));
    }

    protected pixels(picture: SimilarPicture): string {
        return picture.width && picture.height ? `${picture.width} × ${picture.height} · ` : '';
    }

    protected confirmLabel(file: LibraryItem): string {
        return $localize`Remove “${file.name}:name:”`;
    }

    protected othersOf(file: LibraryItem): LibraryItem[] {
        return this.pictures()
            .map((picture) => picture.file)
            .filter((other) => other.path !== file.path);
    }

    protected confirm(file: LibraryItem): void {
        this.confirming.set(file.path);
        this.keep.set(this.othersOf(file)[0]?.path ?? '');
    }

    protected async remove(file: LibraryItem): Promise<void> {
        const keepPath = this.keep();
        try {
            const result = await whileBusy(this.removing, () => this.pictureApi.remove(file.path, keepPath));
            this.confirming.set(null);
            this.removedPaths.update((paths) => new Set([...paths, file.path]));
            const trashId = result.trashId;
            const text = removedText(file.name, typeof trashId === 'number', keepPath, !!file.tags?.length);
            if (typeof trashId !== 'number') {
                this.toasts.success(text);
                return;
            }
            this.toasts.success(text, {
                timeout: 10000,
                action: this.undos.add({
                    done: text,
                    hint: $localize`Put it back where it was.`,
                    run: () => this.undo(file, trashId),
                }),
            });
        } catch (error) {
            const reason = (error as Error).message;
            this.toasts.error($localize`Could not remove “${file.name}:name:”: ${reason}:reason:`, 8000);
        }
    }

    /** Puts a removed picture back from the trash; the tags it gave to the picture kept stay there. */
    private async undo(file: LibraryItem, trashId: number): Promise<void> {
        try {
            const result = await this.api.restoreFromTrash(trashId);
            if (isFileConflict(result)) {
                this.toasts.error(notPutBack(file.name, result.detail ?? null));
                return;
            }
        } catch (error) {
            this.toasts.error(notPutBack(file.name, (error as Error).message));
            return;
        }
        this.toasts.success($localize`“${file.name}:name:” is back.`);
        if (this.destroyed) return;
        this.removedPaths.update((paths) => new Set([...paths].filter((path) => path !== file.path)));
    }
}
