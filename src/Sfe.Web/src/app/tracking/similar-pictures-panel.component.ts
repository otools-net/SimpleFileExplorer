import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { BusyDirective } from '../shared/busy.directive';
import { SimilarListing } from './similar-listing';
import { SimilarPictureApi } from './similar-picture-api';
import { SimilarPictureGroupComponent } from './similar-picture-group.component';
import { similarPicturesStatus } from './similar-picture-texts';
import { SimilarPictureGroup, SimilarPictureResults } from './tracking.models';
import { StatusBoxComponent } from './tracking-parts';

/**
 * Groups of pictures that look alike in other files (another size, quality or format, slightly cropped), from the
 * last comparison of the fingerprints SFE makes from the thumbnails. The first picture of a group has the most
 * pixels; the others show how alike they are to it. A comparison runs on the server in the background
 * (`SimilarListing`); a picture can be removed in favour of another one of its group when duplicates can be.
 */
@Component({
    selector: 'sfe-similar-pictures-panel',
    imports: [BusyDirective, StatusBoxComponent, SimilarPictureGroupComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'settings-panel', role: 'tabpanel' },
    templateUrl: './similar-pictures-panel.component.html',
})
export class SimilarPicturesPanelComponent extends SimilarListing<SimilarPictureGroup, SimilarPictureResults> {
    private readonly api = inject(SimilarPictureApi);

    protected readonly status = computed(() => similarPicturesStatus(this.result(), this.failure()));
    protected readonly canRemove = computed(() => !!this.result()?.canRemove);
    protected readonly permanent = computed(() => !!this.result()?.removesPermanently);

    protected scopeKey(): string {
        return 'sfe.similarPictures.folderOnly';
    }

    protected fetch(query: { path: string; after: string | null }): Promise<SimilarPictureResults> {
        return this.api.find(query);
    }

    protected start(): Promise<unknown> {
        return this.api.compare();
    }

    protected loadMoreFailed(reason: string): string {
        return $localize`Could not load more similar pictures: ${reason}:reason:`;
    }

    protected compareFailed(reason: string): string {
        return $localize`Could not compare the pictures: ${reason}:reason:`;
    }
}
