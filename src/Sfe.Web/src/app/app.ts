import { GLOBAL_KEYS } from './keys/global-keys';
import { pressed } from './keys/key-binding';
import { ChangeDetectionStrategy, Component, DestroyRef, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { trackScrollbarWidth } from './core/browser/scrollbar-width';
import { UndoHistory } from './core/feedback/undo-history';
import { NewSignInNotices } from './account/new-sign-ins';
import { ContextMenuComponent } from './menus/context-menu';
import { IconSpriteComponent } from './shared/icon-sprite.component';
import { ToastsComponent } from './shared/toasts.component';

/** Where Ctrl+Z is the field's or the dialog's own: text typed, a dialog open (the viewer and editors are dialogs). */
const OWN_UNDO =
    'input:not([type="checkbox"]), select, textarea, dialog, [contenteditable]:not([contenteditable="false"])';

/**
 * The pages (see app.routes.ts), with the icons they use, the toasts and the context menu (every right click).
 * Ctrl+Z (⌘Z) undoes the tab's latest action that can be (`UndoHistory`), on every page.
 */
@Component({
    selector: 'sfe-root',
    imports: [RouterOutlet, IconSpriteComponent, ToastsComponent, ContextMenuComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { '(document:keydown)': 'onKeydown($event)' },
    template: `
        <sfe-icon-sprite />
        <router-outlet />
        <sfe-toasts />
        <sfe-context-menu />
    `,
})
export class App {
    private readonly undos = inject(UndoHistory);

    constructor() {
        inject(DestroyRef).onDestroy(trackScrollbarWidth());
        inject(NewSignInNotices).start();
    }

    protected onKeydown(event: KeyboardEvent): void {
        if (
            event.defaultPrevented ||
            !pressed(event, GLOBAL_KEYS.undo) ||
            (event.target as Element | null)?.closest?.(OWN_UNDO)
        )
            return;
        if (this.undos.undoLatest()) event.preventDefault();
    }
}
