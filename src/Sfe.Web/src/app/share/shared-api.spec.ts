import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiError } from '../core/api/api-error';
import { SharedApi } from './shared-api';

describe('SharedApi', () => {
    let api: SharedApi;
    let http: HttpTestingController;

    beforeEach(() => {
        TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
        api = TestBed.inject(SharedApi);
        http = TestBed.inject(HttpTestingController);
    });

    afterEach(() => http.verify());

    it('posts the token and password to open, with the header the request guard needs', async () => {
        const opened = api.open('the-token', 'secret');
        const request = http.expectOne('api/v1/shared/open');
        request.flush({ needsPassword: true, share: null });

        expect(request.request.method).toBe('POST');
        expect(request.request.body).toEqual({ token: 'the-token', password: 'secret' });
        expect(request.request.headers.get('X-SFE-Request')).toBe('1');
        expect(await opened).toEqual({ needsPassword: true, share: null });
    });

    it('reads the summary and a page of items by the share id, never with the token', async () => {
        void api.summary(7);
        http.expectOne('api/v1/shared/7').flush({});
        const page = api.items(7, '3/sub', 200);
        const request = http.expectOne((r) => r.url === 'api/v1/shared/7/items');
        request.flush({ items: [], total: 0, next: null });

        expect(request.request.params.get('path')).toBe('3/sub');
        expect(request.request.params.get('from')).toBe('200');
        expect((await page).total).toBe(0);
    });

    it('rejects a refusal as an ApiError with its status and problem type', async () => {
        const summary = api.summary(7);
        http.expectOne('api/v1/shared/7').flush(
            { type: 'share-gone', detail: 'Nothing was found at this link.' },
            { status: 404, statusText: 'Not Found' },
        );

        const error = await summary.catch((e: unknown) => e);
        expect(error).toBeInstanceOf(ApiError);
        expect((error as ApiError).status).toBe(404);
        expect((error as ApiError).type).toBe('share-gone');
    });

    it('builds relative addresses of files, previews and zips', () => {
        expect(api.raw(7, 'a b/c.jpg')).toBe('api/v1/shared/7/raw?path=a+b%2Fc.jpg');
        expect(api.raw(7, 'c.jpg', true)).toBe('api/v1/shared/7/raw?path=c.jpg&download=true');
        expect(api.thumbnail(7, '3')).toBe('api/v1/shared/7/thumbnail?path=3');
        expect(api.zip(7)).toBe('api/v1/shared/7/zip');
        expect(api.zip(7, 'sub')).toBe('api/v1/shared/7/zip?path=sub');
    });
});
