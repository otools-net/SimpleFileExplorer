import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { formatDate } from '../core/format';
import { ActivityLine } from '../core/models/activity.models';
import { ListingStore } from '../library/listing.store';
import { IconComponent } from '../shared/icon.component';
import { folderName, lineText } from './activity-texts';

/** The icon of each kind of line; a scan's new files and new folders have their own. */
const KIND_ICONS: Record<ActivityLine['kind'], string> = {
    added: 'file-plus',
    moved: 'forward',
    copied: 'file',
    renamed: 'pen',
    deleted: 'trash',
    restored: 'undo',
    tagged: 'tag',
};

/**
 * One line of the activity (agents/docs/features/activity.md): its sentence, when, the folder it happened in (a link
 * to it), and the items it names, each opening the file in its folder's viewer or the folder: one item beside the
 * folder, several in a list under it (not in the `compact` card).
 */
@Component({
    selector: 'sfe-activity-line',
    imports: [NgTemplateOutlet, RouterLink, IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'activity-line', '[attr.data-kind]': 'line().kind', '[attr.data-path]': 'line().path' },
    styleUrl: '../../styles/activity-line.css',
    templateUrl: './activity-line.component.html',
})
export class ActivityLineComponent {
    private readonly store = inject(ListingStore);

    readonly line = input.required<ActivityLine>();
    /** Without the names (the dashboard's card). */
    readonly compact = input(false);

    protected readonly text = computed(() => lineText(this.line()));
    protected readonly when = computed(() => formatDate(this.line().at));
    protected readonly folder = computed(() => folderName(this.line().path));
    protected readonly icon = computed(() => {
        const line = this.line();
        if (line.kind === 'added' && line.actor === 'none') return 'scan';
        if (line.kind === 'added' && line.folders) return 'folder-plus';
        return KIND_ICONS[line.kind];
    });
    /** What a delete names is gone: its names are text only. */
    protected readonly opensNames = computed(() => this.line().kind !== 'deleted' && this.line().names.length > 0);
    /** One item: its link goes beside the folder's (the sentence names it already). */
    protected readonly single = computed(() => this.line().count === 1 && this.opensNames());

    protected folderParams(path: string) {
        return this.store.libraryParams(path);
    }

    protected pathOf(name: string): string {
        const folder = this.line().path;
        return folder ? `${folder}/${name}` : name;
    }

    /** A plain click opens the file in its folder's viewer; others (a new tab) follow the folder's link. */
    protected open(event: MouseEvent, name: string): void {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        this.store.reveal(this.pathOf(name), null, true);
    }
}
