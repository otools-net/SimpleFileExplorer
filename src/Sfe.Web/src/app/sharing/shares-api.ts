import { HttpHeaders } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Api } from '../core/api/api.service';
import { API_BASE, ApiRequests } from '../core/api/api-requests';
import {
    PublicShareDetail,
    PublicShareInfo,
    PublicSharePage,
    ShareOptionsInput,
    ShareTargetInput,
    ShareUpdateInput,
} from './share.models';

/**
 * The routes of public shares for their owners (`me/shares`) and the space's administrators (`access/shares`). Apart
 * from `Api`, so that they come with the share dialog and the lists rather than with the first page. A 409
 * (`shares-off`) rejects as other refusals do.
 */
@Injectable({ providedIn: 'root' })
export class SharesApi extends ApiRequests {
    private readonly main = inject(Api);

    /** Makes a share; its `link` is relative to the app's address. */
    create(target: ShareTargetInput, options: ShareOptionsInput): Promise<PublicShareInfo> {
        return this.changeOrRefused<PublicShareInfo>('POST', 'me/shares', { ...target, ...options });
    }

    /** One of the account's shares, with its items. */
    detail(id: number): Promise<PublicShareDetail> {
        return this.page(`me/shares/${id}`);
    }

    change(id: number, update: ShareUpdateInput): Promise<PublicShareInfo> {
        const request = this.http.patch<PublicShareInfo>(`${API_BASE}me/shares/${id}`, update, {
            headers: this.headers(true),
        });
        return this.send(request, undefined, true, false);
    }

    end(id: number): Promise<void> {
        return this.changeOrRefused<void>('DELETE', `me/shares/${id}`);
    }

    /** A page of the account's shares, every space's (`before`: the previous page's `next`). */
    mine(before: number | null): Promise<PublicSharePage> {
        return this.page('me/shares', before);
    }

    /** A page of the space's shares (`allSpaces`: every space's, server administrators only). */
    space(before: number | null, allSpaces: boolean): Promise<PublicSharePage> {
        return this.page('access/shares', before, allSpaces ? { allSpaces } : {});
    }

    /** Ends any share of the space (its administrators). */
    endInSpace(id: number): Promise<void> {
        return this.changeOrRefused<void>('DELETE', `access/shares/${id}`);
    }

    /** The space the page shows is sent as `Api` sends it, so a space switched in another tab is noticed. */
    protected override headers(changes: boolean): HttpHeaders {
        this.tenantId = this.main.tenantId;
        return super.headers(changes);
    }

    private page<T>(url: string, before: number | null = null, query: Record<string, boolean> = {}): Promise<T> {
        return this.getOrRefused<T>(url, before === null ? query : { ...query, before });
    }
}
