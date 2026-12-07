import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal } from '@angular/core';
import { ConfigService, withVersion } from '../../core/config.service';
import { LibraryItem } from '../../core/models/models';
import { FILE_SOURCE } from '../file-source';
import { FileFormat } from '../formats';

/**
 * A Photoshop, Illustrator or EPS file (agents/docs/features/design-files.md), shown by the picture the server takes
 * out of it: a Photoshop document's composite picture, else the preview its program saved in it; then the thumbnail;
 * with a word saying so and the way to download it.
 */
@Component({
    selector: 'sfe-design-view',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'text-view design-view' },
    template: `
        @if (shown(); as shown) {
            <img class="design-picture" [src]="shown" alt="The picture saved in the file" i18n-alt (error)="next()" />
            <p class="design-note" i18n>
                SFE shows the picture that is saved in this file, without its layers. Download the file to work on it
                in its program.
            </p>
        } @else {
            <p class="design-note" i18n>
                This file holds no picture that SFE can show. Download it to open it in its program.
            </p>
        }
        @if (download(); as download) {
            <a class="button" [href]="download" download i18n>Download</a>
        }
    `,
    styles: `
        :host {
            display: flex;
            flex-direction: column;
            align-items: center;
            justify-content: center;
            gap: 1rem;
            padding: 1rem;
            overflow: auto;
        }
        .design-picture {
            max-width: 100%;
            max-height: 75vh;
            object-fit: contain;
            box-shadow: 0 2px 12px rgb(0 0 0 / 0.35);
        }
        .design-note {
            max-width: 36rem;
            margin: 0;
            text-align: center;
        }
    `,
})
export class DesignViewComponent {
    private readonly config = inject(ConfigService);
    private readonly source = inject(FILE_SOURCE);

    readonly item = input.required<LibraryItem>();
    readonly format = input<FileFormat | null>(null);
    /** Opened ready to be changed: these files are only shown. */
    readonly edit = input(false);

    /** The server's picture of the file, then its thumbnail; none without thumbnails or for a connection's file. */
    private readonly sources = computed(() => {
        const item = this.item();
        if (!this.config.value.features.thumbnails || !this.source.library) return [];
        const links = this.config.links;
        return [links.picture(item.path), links.thumbnail(item.path)].map((url) => withVersion(url, item));
    });
    /** Which of `sources` is tried: reset for each file. */
    private readonly tried = linkedSignal({ source: this.sources, computation: () => 0 });
    protected readonly shown = computed(() => this.sources()[this.tried()] ?? null);
    protected readonly download = computed(() => this.source.download(this.item()));

    /** The picture could not be shown: the next source. */
    protected next(): void {
        this.tried.update((tried) => tried + 1);
    }
}
