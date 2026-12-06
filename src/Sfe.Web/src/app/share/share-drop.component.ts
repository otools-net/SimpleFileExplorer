import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { formatSize } from '../core/format';
import { droppedFiles } from '../files/uploads/picked-files';
import { IconComponent } from '../shared/icon.component';
import { DropItem, ShareDrop } from './share-drop';
import { dropTexts } from './share-drop-texts';

/**
 * What a guest of a link that receives files sees (agents/docs/features/file-drop.md): a place to drop files or to
 * choose them, and the files being sent with their progress. Nothing of the folder is shown: the server gives none.
 */
@Component({
    selector: 'sfe-share-drop',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'share-drop', '(window:beforeunload)': 'warn($event)' },
    templateUrl: './share-drop.component.html',
})
export class ShareDropComponent {
    readonly drop = input.required<ShareDrop>();
    /** The largest file the link takes, in bytes; null when only its total limits a file. */
    readonly maxFileBytes = input<number | null>(null);

    protected readonly texts = dropTexts;
    protected readonly over = signal(false);
    protected readonly maxNote = computed(() => {
        const max = this.maxFileBytes();
        return max === null ? null : this.texts.maxFile(formatSize(max));
    });
    protected readonly finished = computed(() =>
        this.drop()
            .items()
            .some((i) => isFinished(i)),
    );

    protected dragOver(event: DragEvent): void {
        if (!event.dataTransfer?.types.includes('Files')) return;
        event.preventDefault();
        event.dataTransfer.dropEffect = 'copy';
        this.over.set(true);
    }

    protected dragLeave(): void {
        this.over.set(false);
    }

    protected async dropped(event: DragEvent): Promise<void> {
        event.preventDefault();
        this.over.set(false);
        if (!event.dataTransfer) return;
        // Folders are walked, their files sent by their own names.
        const files = await droppedFiles(event.dataTransfer);
        this.drop().add(files.map((picked) => picked.file));
    }

    protected picked(event: Event): void {
        const field = event.target as HTMLInputElement;
        this.drop().add([...(field.files ?? [])]);
        field.value = '';
    }

    protected percent(item: DropItem): number {
        return item.size ? Math.round((item.sent / item.size) * 100) : 100;
    }

    protected progress(item: DropItem): string {
        return this.texts.progress(formatSize(item.sent), formatSize(item.size));
    }

    protected canRetry = (item: DropItem): boolean => item.state === 'failed' || item.state === 'cancelled';
    protected canCancel = (item: DropItem): boolean => item.state === 'queued' || item.state === 'sending';

    /** Closing the page while files are being sent asks first. */
    protected warn(event: BeforeUnloadEvent): void {
        if (!this.drop().busy()) return;
        event.preventDefault();
        event.returnValue = '';
    }
}

function isFinished(item: DropItem): boolean {
    return item.state === 'done' || item.state === 'failed' || item.state === 'cancelled';
}
