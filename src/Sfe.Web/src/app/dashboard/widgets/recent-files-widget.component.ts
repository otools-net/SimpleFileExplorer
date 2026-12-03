import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api/api.service';
import { kindIcon } from '../../core/format';
import { parentPath } from '../../core/paths';
import { ToastService } from '../../core/feedback/toast.service';
import { RecentFile } from '../../library/library.models';
import { ListingStore } from '../../library/listing.store';
import { IconComponent } from '../../shared/icon.component';
import { formatRelative } from '../../tasks/tasks';

/** Files the card lists; the server keeps more (50). */
export const RECENT_FILES_SHOWN = 10;

/**
 * The dashboard's Recent files: the files of the library the account opened lately, newest first, each opening in
 * its folder (in the viewer when it has one); those not there any more are faded. Forget clears the list.
 */
@Component({
    selector: 'sfe-recent-files-widget',
    imports: [RouterLink, IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'recent-files-widget' },
    template: `
        <ul class="quick-link-list">
            @for (file of files(); track file.path) {
                <li class="quick-link dashboard-recent" [class.missing]="!file.exists" [attr.data-recent]="file.path">
                    <a class="quick-link-target" routerLink="/" [queryParams]="folderParams(file)" [title]="hint(file)"
                       (click)="open($event, file)">
                        <svg [sfeIcon]="icon(file)"></svg><span class="quick-link-name">{{ file.name }}</span>
                    </a>
                    <time class="dashboard-card-note" [attr.datetime]="file.openedAt">{{ ago(file) }}</time>
                </li>
            }
        </ul>
        @if (state() === 'failed') {
            <p class="dashboard-card-note" i18n>Your recent files could not be read.</p>
        } @else if (state() === 'ready' && !files().length) {
            <p class="dashboard-card-note" i18n>No recent files yet. The files you open show here.</p>
        } @else if (files().length) {
            <button type="button" class="button small dashboard-recent-forget" (click)="forget()"
                    title="Empty this list; the files stay where they are (asks first)." i18n-title i18n>Forget</button>
        }
    `,
})
export class RecentFilesWidgetComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);

    protected readonly files = signal<RecentFile[]>([]);
    protected readonly state = signal<'loading' | 'ready' | 'failed'>('loading');

    async ngOnInit(): Promise<void> {
        try {
            this.files.set((await this.api.recentFiles()).slice(0, RECENT_FILES_SHOWN));
            this.state.set('ready');
        } catch {
            this.state.set('failed');
        }
    }

    protected folderParams(file: RecentFile) {
        return this.store.libraryParams(parentPath(file.path));
    }

    protected icon(file: RecentFile): string {
        return kindIcon[file.kind];
    }

    protected ago(file: RecentFile): string {
        return formatRelative(file.openedAt);
    }

    protected hint(file: RecentFile): string {
        const where = `/${file.path}`;
        return file.exists
            ? $localize`Open ${where}:place:.`
            : $localize`${where}:place:: not there any more (moved, renamed or deleted).`;
    }

    /** A plain click opens the file in its folder; others (a new tab) follow the folder's link. */
    protected open(event: MouseEvent, file: RecentFile): void {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        if (!file.exists) {
            this.toasts.warning(this.hint(file));
            return;
        }
        this.store.reveal(file.path, null, true);
    }

    protected async forget(): Promise<void> {
        if (!confirm($localize`Forget your recent files? The files stay where they are.`)) return;
        try {
            await this.api.clearRecentFiles();
            this.files.set([]);
            this.toasts.success($localize`Recent files forgotten.`);
        } catch (error) {
            this.toasts.error($localize`Could not forget your recent files: ${(error as Error).message}:reason:`);
        }
    }
}
