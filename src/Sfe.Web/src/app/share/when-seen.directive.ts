import { DestroyRef, Directive, ElementRef, inject, output } from '@angular/core';

/** Tells when its element comes near the screen (a listing's end: its next page is loaded then). */
@Directive({ selector: '[sfeWhenSeen]' })
export class WhenSeenDirective {
    readonly sfeWhenSeen = output<void>();

    constructor() {
        const element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
        if (typeof IntersectionObserver === 'undefined') return;
        const observer = new IntersectionObserver(
            (entries) => {
                if (entries.some((entry) => entry.isIntersecting)) this.sfeWhenSeen.emit();
            },
            { rootMargin: '600px 0px' },
        );
        observer.observe(element);
        inject(DestroyRef).onDestroy(() => observer.disconnect());
    }
}
