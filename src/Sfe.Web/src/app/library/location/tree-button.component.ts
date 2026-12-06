import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { Dialogs } from '../dialogs.service';

/**
 * The location bar's tree button, on narrow screens only (`styles/location.css`), where the sidebar is a drawer: it
 * opens the folder tree in a sheet (agents/docs/features/folder-tree.md).
 */
@Component({
    selector: 'button[sfeTreeButton]',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        type: 'button',
        class: 'icon-button small ghost location-tree',
        '[title]': 'title',
        '[attr.aria-label]': 'label',
        'aria-haspopup': 'dialog',
        '(click)': 'dialogs.folderTree()?.open()',
    },
    template: `<svg sfeIcon="folder-tree"></svg>`,
})
export class TreeButtonComponent {
    protected readonly dialogs = inject(Dialogs);
    protected readonly label = $localize`Folders`;
    protected readonly title = $localize`Show the folders of the library as a tree.`;
}
