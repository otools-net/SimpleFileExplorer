import { Directive, ElementRef, inject, signal } from '@angular/core';

/**
 * A preview of a shared picture or video (`shared/{id}/thumbnail`): shown once loaded (the tiles' fade in), its tile
 * taking its shape (`--ratio`, as the library's tiles); removed when there is none (the placeholder stays).
 */
@Directive({
    selector: 'img[sfeShareThumb]',
    host: {
        alt: '',
        loading: 'lazy',
        decoding: 'async',
        '[class.loaded]': 'loaded()',
        '[hidden]': 'failed()',
        '(load)': 'onLoad()',
        '(error)': 'failed.set(true)',
    },
})
export class ShareThumbDirective {
    private readonly image = inject<ElementRef<HTMLImageElement>>(ElementRef).nativeElement;
    protected readonly loaded = signal(false);
    protected readonly failed = signal(false);

    protected onLoad(): void {
        const { naturalWidth, naturalHeight } = this.image;
        if (naturalWidth && naturalHeight)
            this.image
                .closest<HTMLElement>('.tile')
                ?.style.setProperty('--ratio', String(naturalWidth / naturalHeight));
        this.loaded.set(true);
    }
}
