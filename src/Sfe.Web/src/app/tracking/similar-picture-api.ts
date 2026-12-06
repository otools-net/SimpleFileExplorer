import { inject, Injectable } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ApiRequests } from '../core/api/api-requests';
import { RemovedDuplicate } from '../core/models/task.models';
import { SimilarPictureResults } from './tracking.models';

/**
 * The routes of similar pictures, apart from `Api` so that they load with the "Duplicates & moves" pages rather than
 * with the first download. Requests carry the library of `Api` (its `tenantId`).
 */
@Injectable({ providedIn: 'root' })
export class SimilarPictureApi extends ApiRequests {
    private readonly api = inject(Api);

    /** Groups of similar pictures of the last comparison, with its status. */
    find(query: { path: string; after: string | null }): Promise<SimilarPictureResults> {
        this.tenantId = this.api.tenantId;
        return this.get<SimilarPictureResults>('similar-pictures', query);
    }

    /** Starts comparing the pictures (nothing while a comparison runs). */
    compare(): Promise<SimilarPictureResults['status']> {
        this.tenantId = this.api.tenantId;
        return this.post<SimilarPictureResults['status']>('similar-pictures');
    }

    /** Deletes the picture at `path` after adding its tags to `keep`, a picture of its group. */
    remove(path: string, keep: string): Promise<RemovedDuplicate> {
        this.tenantId = this.api.tenantId;
        return this.post<RemovedDuplicate>('similar-pictures/remove', { path, keep });
    }
}
