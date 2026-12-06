import { ChangeDetectionStrategy, Component, signal, viewChild } from '@angular/core';
import { SheetComponent } from '../../shared/sheet.component';
import { registerDialog } from '../dialogs.service';
import { FolderTreeComponent } from './folder-tree.component';

/**
 * The folder tree in a sheet, for narrow screens where the sidebar is a drawer (agents/docs/features/folder-tree.md):
 * opened by the location bar's tree button, closed once a folder is picked. Made when opened, so the tree reads
 * nothing while it is closed.
 */
@Component({
    selector: 'sfe-folder-tree-sheet',
    imports: [SheetComponent, FolderTreeComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <sfe-sheet #sheet heading="Folders" i18n-heading variant="folder-tree-sheet" (closed)="shown.set(false)">
            @if (shown()) {
                <sfe-folder-tree [rowHeight]="40" (picked)="sheet.close()" />
            }
            <span sheetFooter class="spacer"></span>
            <button sheetFooter type="button" class="button" (click)="sheet.close()" i18n>Close</button>
        </sfe-sheet>
    `,
})
export class FolderTreeSheetDialog {
    private readonly sheet = viewChild.required<SheetComponent>('sheet');
    protected readonly shown = signal(false);

    constructor() {
        registerDialog((dialogs) => dialogs.folderTree, this);
    }

    open(): void {
        this.shown.set(true);
        this.sheet().open();
    }
}
