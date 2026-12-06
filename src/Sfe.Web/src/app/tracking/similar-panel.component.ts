import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Api } from '../core/api/api.service';
import { formatDuration, formatSize } from '../core/format';
import { icu } from '../core/i18n/icu';
import { SimilarVideoResults } from './tracking.models';
import { BusyDirective } from '../shared/busy.directive';
import { SimilarListing } from './similar-listing';
import { StatusBoxComponent, TrackingFileComponent } from './tracking-parts';
import { moreVideos, similarStatus } from './tracking-texts';

type Group = SimilarVideoResults['groups'][number];

/**
 * Groups of videos showing the same pictures in other files (another resolution, quality or format, trimmed), from
 * the last comparison of the fingerprints made with the trickplay. The first video of a group is the longest; the
 * others show their match: the share of frames they have in common with it. A comparison runs on the server in the
 * background: the status is polled while `isOpen()` (`SimilarListing`).
 */
@Component({
    selector: 'sfe-similar-panel',
    imports: [BusyDirective, StatusBoxComponent, TrackingFileComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'settings-panel', role: 'tabpanel' },
    templateUrl: './similar-panel.component.html',
})
export class SimilarPanelComponent extends SimilarListing<Group, SimilarVideoResults> {
    private readonly api = inject(Api);

    protected readonly size = formatSize;
    protected readonly duration = formatDuration;

    protected readonly status = computed(() => similarStatus(this.result(), this.failure()));

    protected readonly videosText = (count: number) =>
        icu($localize`{count, plural, one {# video} other {# videos}}`, { count });
    protected readonly moreText = (group: Group) => moreVideos(group.count - group.videos.length);

    protected scopeKey(): string {
        return 'sfe.similarVideos.folderOnly';
    }

    protected fetch(query: { path: string; after: string | null }): Promise<SimilarVideoResults> {
        return this.api.similarVideos(query);
    }

    protected start(): Promise<unknown> {
        return this.api.compareVideos();
    }

    protected loadMoreFailed(reason: string): string {
        return $localize`Could not load more similar videos: ${reason}:reason:`;
    }

    protected compareFailed(reason: string): string {
        return $localize`Could not compare the videos: ${reason}:reason:`;
    }
}
