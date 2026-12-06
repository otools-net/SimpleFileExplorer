import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { readPreference, writePreference } from '../../core/browser/preferences';
import { IconComponent } from '../../shared/icon.component';
import { SidebarService } from '../sidebar/sidebar.service';
import { FolderTreeComponent } from './folder-tree.component';

/** Whether this browser's user folded the tree: `'folded'`, else open. */
const FOLDED_PREFERENCE = 'sfe.folderTree.folded';

/**
 * The sidebar's **Folders** section (agents/docs/features/folder-tree.md): the folder tree under a heading that folds
 * it, the choice kept in this browser. Not drawn where the sidebar is a drawer (narrow screens): the location bar's
 * tree button opens it in a sheet there.
 */
@Component({
    selector: 'section[sfeFolderTree]',
    imports: [IconComponent, FolderTreeComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'sidebar-section folder-tree-section', '[hidden]': 'sidebar.narrowScreen()' },
    template: `
        <div class="sidebar-heading">
            <h2>
                <button
                    type="button"
                    class="sidebar-fold"
                    [attr.aria-expanded]="open()"
                    [attr.aria-controls]="open() ? 'sidebar-folder-tree' : null"
                    [title]="open() ? foldTitle : showTitle"
                    (click)="toggle()"
                >
                    <svg sfeIcon="down"></svg><ng-container i18n>Folders</ng-container>
                </button>
            </h2>
        </div>
        @if (open() && !sidebar.narrowScreen()) {
            <sfe-folder-tree id="sidebar-folder-tree" />
        }
    `,
})
export class FolderTreePaneComponent {
    protected readonly sidebar = inject(SidebarService);
    protected readonly open = signal(readPreference(FOLDED_PREFERENCE) !== 'folded');
    protected readonly foldTitle = $localize`Fold the folder tree.`;
    protected readonly showTitle = $localize`Show the folder tree.`;

    protected toggle(): void {
        this.open.update((open) => !open);
        writePreference(FOLDED_PREFERENCE, this.open() ? 'open' : 'folded');
    }
}
