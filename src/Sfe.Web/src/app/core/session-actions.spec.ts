import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { FakeCaches } from '../../testing/fake-caches';
import { mockApi, testProviders } from '../../testing/fakes';
import { RECEIVED_CACHE } from './browser/received-inbox';
import { SessionActions } from './session-actions';

describe('session actions', () => {
    afterEach(() => {
        vi.unstubAllGlobals();
        vi.restoreAllMocks();
        TestBed.resetTestingModule();
    });

    it('signing out forgets the files shared to SFE and not uploaded, and keeps the app itself', async () => {
        const storage = new FakeCaches();
        vi.stubGlobal('caches', storage);
        await storage.open(RECEIVED_CACHE);
        await storage.open('sfe-shell-v1');
        const api = mockApi();
        api.signOut.mockResolvedValue({} as Awaited<ReturnType<typeof api.signOut>>);
        TestBed.configureTestingModule({ providers: testProviders(api) });
        const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

        await TestBed.inject(SessionActions).signOut();

        expect(await storage.keys()).toEqual(['sfe-shell-v1']);
        expect(navigate).toHaveBeenCalledWith(['/login']);
    });
});
