import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { PhotoProperties } from '../file.models';
import { cameraText, exposureText, hasDetails, placeText, takenText } from './photo-texts';

/**
 * The details that a picture or video holds, in its properties sheet: read from the file when the sheet opens (the
 * date taken, camera, lens, exposure, place, title and keywords), or what the index kept when the file can't be read.
 */
@Component({
    selector: 'sfe-photo-details',
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './photo-details.component.html',
})
export class PhotoDetailsComponent {
    private readonly api = inject(Api);

    /** The library path of the file. */
    readonly path = input.required<string>();
    /** A video's details are headed so. */
    readonly video = input(false);

    protected readonly photoLabel = $localize`Photo details`;
    protected readonly videoLabel = $localize`Video details`;
    protected readonly photo = signal<PhotoProperties | null>(null);
    protected readonly failed = signal(false);

    protected readonly taken = computed(() => {
        const photo = this.photo();
        return photo ? takenText(photo.takenAt, photo.takenAtOffset) : '';
    });
    protected readonly camera = computed(() => {
        const photo = this.photo();
        return photo ? cameraText(photo.cameraMake, photo.cameraModel) : '';
    });
    protected readonly exposure = computed(() => {
        const photo = this.photo();
        return photo ? exposureText(photo) : '';
    });
    protected readonly place = computed(() => {
        const photo = this.photo();
        return photo ? placeText(photo.latitude, photo.longitude) : '';
    });
    protected readonly empty = computed(() => {
        const photo = this.photo();
        return photo !== null && !hasDetails(photo);
    });

    constructor() {
        effect((onCleanup) => {
            const path = this.path();
            const request = new AbortController();
            onCleanup(() => request.abort());
            this.photo.set(null);
            this.failed.set(false);
            this.api.photoProperties(path, request.signal).then(
                (photo) => {
                    if (!request.signal.aborted) this.photo.set(photo);
                },
                () => {
                    if (!request.signal.aborted) this.failed.set(true);
                },
            );
        });
    }
}
