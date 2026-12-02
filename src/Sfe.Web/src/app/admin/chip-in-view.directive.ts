import { afterNextRender, Directive, effect, ElementRef, inject, Injector, input } from '@angular/core';

/**
 * Phones: the sub-pages' chips are one line that scrolls sideways; the one shown (`sfeChipInView`) is brought into
 * view.
 */
@Directive({ selector: '[sfeChipInView]' })
export class ChipInViewDirective {
    readonly sfeChipInView = input.required<string>();

    constructor() {
        const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
        const injector = inject(Injector);
        effect(() => {
            this.sfeChipInView();
            // Drawn with the strip (its section loaded), and again when another sub-page is chosen.
            afterNextRender(() => showChip(host.querySelector<HTMLElement>('[aria-selected="true"]')), { injector });
        });
    }
}

/** Scrolls the line of chips (phones) so that `chip` is fully in view, with a little room beside it. */
export function showChip(chip: HTMLElement | null): void {
    const strip = chip?.parentElement;
    if (!chip || !strip) return;
    const box = strip.getBoundingClientRect();
    const own = chip.getBoundingClientRect();
    if (own.left < box.left) strip.scrollLeft += own.left - box.left - 12;
    else if (own.right > box.right) strip.scrollLeft += own.right - box.right + 12;
}
