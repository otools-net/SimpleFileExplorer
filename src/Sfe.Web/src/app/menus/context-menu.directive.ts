import { DestroyRef, Directive, ElementRef, inject, input } from '@angular/core';
import { ContextMenu } from './context-menu.service';
import { MenuTarget } from './menu-target';

/** The host element of the component or directive calling it has the menu of `target` (called while it is made). */
export function useContextMenu(target: () => MenuTarget | null): void {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const menu = inject(ContextMenu);
    menu.register(host, target);
    const listener = (event: MouseEvent) => menu.fromEvent(event, target(), host);
    host.addEventListener('contextmenu', listener);
    inject(DestroyRef).onDestroy(() => host.removeEventListener('contextmenu', listener));
}

/** The page of the component calling it has the menu of `target` while it is shown (called while it is made). */
export function usePageMenu(target: MenuTarget): void {
    const menu = inject(ContextMenu);
    menu.page.set(target);
    inject(DestroyRef).onDestroy(() => {
        if (menu.page() === target) menu.page.set(null);
    });
}

/** `[sfeContextMenu]="target"`: the element has the menu of `target` (none: null). */
@Directive({ selector: '[sfeContextMenu]' })
export class ContextMenuDirective {
    readonly sfeContextMenu = input<MenuTarget | null>(null);

    constructor() {
        useContextMenu(() => this.sfeContextMenu());
    }
}
