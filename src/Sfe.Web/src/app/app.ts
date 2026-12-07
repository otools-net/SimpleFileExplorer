import { ChangeDetectionStrategy, Component, DestroyRef, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { trackScrollbarWidth } from './core/browser/scrollbar-width';
import { Branding } from './core/branding/branding.service';
import { UndoHistory } from './core/feedback/undo-history';
import { NewSignInNotices } from './account/new-sign-ins';
import { GLOBAL_KEYS } from './keys/global-keys';
import { pressed } from './keys/key-binding';
import { CommandPaletteComponent } from './keys/palette/command-palette.component';
import { KeySheetComponent } from './keys/sheet/key-sheet.component';
import { Shortcuts } from './keys/shortcuts.service';
import { ContextMenuComponent } from './menus/context-menu';
import { IconSpriteComponent } from './shared/icon-sprite.component';
import { isSharePage } from './share/share-address';
import { ToastsComponent } from './shared/toasts.component';
import { MiniPlayerShell } from './player/mini/mini-player-shell';
import { MiniPlayerComponent } from './player/mini/mini-player.component';

/** Where Ctrl+Z is the field's or the dialog's own: text typed, a dialog open (the viewer and editors are dialogs). */
const OWN_UNDO =
    'input:not([type="checkbox"]), select, textarea, dialog, [contenteditable]:not([contenteditable="false"])';

/**
 * The pages (see app.routes.ts), with the icons they use, the toasts and the context menu (every right click).
 * Ctrl+Z (⌘Z) undoes the tab's latest action that can be (`UndoHistory`), on every page; `?` opens the shortcut sheet
 * and Ctrl+K the command palette (`Shortcuts`), both loaded when first opened. The mini player (`MiniPlayerShell`) is
 * here, outside the outlet, so that its music goes on from page to page.
 */
@Component({
    selector: 'sfe-root',
    imports: [
        RouterOutlet,
        IconSpriteComponent,
        ToastsComponent,
        ContextMenuComponent,
        KeySheetComponent,
        CommandPaletteComponent,
        MiniPlayerComponent,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { '(document:keydown)': 'onKeydown($event)' },
    template: `
        <sfe-icon-sprite />
        <router-outlet />
        <sfe-toasts />
        <sfe-context-menu />
        <!-- One chunk for both, fetched soon after the start (Shortcuts.warm): the first Ctrl+K opens at once.
             Loaded by the main trigger, its contents empty until one opens: Angular flags a "prefetch when" beside
             a main "when" trigger as useless (NG8021). -->
        @if (!guestPage) {
            @defer (when shortcuts.warm() || shortcuts.sheet() || shortcuts.palette()) {
                @if (shortcuts.sheet()) {
                    <sfe-key-sheet />
                }
                @if (shortcuts.palette()) {
                    <sfe-command-palette />
                }
            }
            <!-- The music player stays while the pages change below it; loaded once something is queued. -->
            @defer (when miniPlayer.shown()) {
                <sfe-mini-player />
            }
        }
    `,
})
export class App {
    private readonly undos = inject(UndoHistory);
    protected readonly shortcuts = inject(Shortcuts);
    protected readonly miniPlayer = inject(MiniPlayerShell);
    /**
     * The page of a share link, for people without an account: none of the app's keys, palette, sheet or sign-in
     * notices there (agents/docs/features/public-shares.md, §5).
     */
    protected readonly guestPage = isSharePage();

    constructor() {
        inject(DestroyRef).onDestroy(trackScrollbarWidth());
        // The server's name and logo (agents/docs/features/branding.md). Not on the page of a share link, which calls
        // only the guests' routes (its colour still comes with index.html's style sheet).
        if (!this.guestPage) void inject(Branding).load();
        if (!this.guestPage) inject(NewSignInNotices).start();
    }

    protected onKeydown(event: KeyboardEvent): void {
        if (this.guestPage) return;
        if (this.shortcuts.run(event)) {
            event.preventDefault();
            return;
        }
        if (
            event.defaultPrevented ||
            !pressed(event, GLOBAL_KEYS.undo) ||
            (event.target as Element | null)?.closest?.(OWN_UNDO)
        )
            return;
        if (this.undos.undoLatest()) event.preventDefault();
    }
}
