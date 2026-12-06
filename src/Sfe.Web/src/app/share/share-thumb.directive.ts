import { Directive, ElementRef, inject, input, OnInit, signal } from '@angular/core';
import { SharedFiles } from './share-file-source';

/**
 * A preview of a shared picture or video (`shared/{id}/thumbnail`): shown once loaded (the tiles' fade in), its tile
 * taking its shape (`--ratio`, as the library's tiles); removed when there is none (the placeholder stays). One that
 * fails while the pass has ended is asked again once the link opened again (`SharedFiles.renewed`).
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
        '(error)': 'onError()',
    },
})
export class ShareThumbDirective implements OnInit {
    private readonly image = inject<ElementRef<HTMLImageElement>>(ElementRef).nativeElement;
    /** The share's files (their pass). */
    readonly files = input.required<SharedFiles>({ alias: 'sfeShareThumb' });
    protected readonly loaded = signal(false);
    protected readonly failed = signal(false);
    private askedWith = 0;
    private askedAgain = false;

    ngOnInit(): void {
        this.askedWith = this.files().pass();
    }

    protected onLoad(): void {
        const { naturalWidth, naturalHeight } = this.image;
        if (naturalWidth && naturalHeight)
            this.image
                .closest<HTMLElement>('.tile')
                ?.style.setProperty('--ratio', String(naturalWidth / naturalHeight));
        this.loaded.set(true);
    }

    protected async onError(): Promise<void> {
        const files = this.files();
        if (!this.askedAgain) {
            this.askedAgain = true;
            const src = this.image.getAttribute('src');
            if (src && (await files.renewed(this.askedWith))) {
                this.askedWith = files.pass();
                // Set again: the browser asks for it again, with the new pass.
                this.image.setAttribute('src', src);
                return;
            }
        }
        this.failed.set(true);
    }
}
