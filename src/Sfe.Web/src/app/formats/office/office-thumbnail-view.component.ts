import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { LibraryItem } from '../../core/models/models';
import { FILE_SOURCE } from '../file-source';
import { FileFormat } from '../formats';

/**
 * An office document SFE doesn't read itself (a spreadsheet, a presentation, an OpenDocument file:
 * agents/docs/features/office-previews.md), shown by the thumbnail its program saved in it, with a word saying so and
 * the way to download it.
 */
@Component({
    selector: 'sfe-office-thumbnail-view',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'text-view office-thumbnail-view' },
    template: `
        @if (thumbnail() && !failed()) {
            <img
                class="office-thumbnail"
                [src]="thumbnail()"
                alt="The first page of the document"
                i18n-alt
                (error)="failed.set(true)"
            />
            <p class="office-note" i18n>
                SFE shows this document by the small picture that its program saved in it. Download the document to
                read it in its program.
            </p>
        } @else {
            <p class="office-note" i18n>
                This document holds no picture that SFE can show. Download it to open it in its program.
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
        .office-thumbnail {
            max-width: min(100%, 48rem);
            max-height: 70vh;
            object-fit: contain;
            background: #fff;
            box-shadow: 0 2px 12px rgb(0 0 0 / 0.35);
        }
        .office-note {
            max-width: 36rem;
            margin: 0;
            text-align: center;
        }
    `,
})
export class OfficeThumbnailViewComponent {
    private readonly config = inject(ConfigService);
    private readonly source = inject(FILE_SOURCE);

    readonly item = input.required<LibraryItem>();
    readonly format = input<FileFormat | null>(null);
    /** Opened ready to be changed: these documents are only shown. */
    readonly edit = input(false);

    /** The server's thumbnail of the document; null without thumbnails (no ffmpeg) or for a connection's file. */
    protected readonly thumbnail = computed(() =>
        this.config.value.features.thumbnails && this.source.library
            ? this.config.links.thumbnail(this.item().path)
            : null,
    );
    /** The thumbnail could not be shown (the document holds none): reset for each document. */
    protected readonly failed = linkedSignal({ source: this.item, computation: () => false });
    protected readonly download = computed(() => this.source.download(this.item()));
}
