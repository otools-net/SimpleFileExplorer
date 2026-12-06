import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { FakeCaches } from '../../testing/fake-caches';
import { fakeConfig, loadConfig, mockApi, testProviders } from '../../testing/fakes';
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

    it("signing out of a proxy's session opens the proxy's sign-out page", async () => {
        vi.stubGlobal('caches', new FakeCaches());
        const api = mockApi();
        api.signOut.mockResolvedValue({ signOutAddress: 'https://example.com/logout' } as Awaited<
            ReturnType<typeof api.signOut>
        >);
        TestBed.configureTestingModule({ providers: testProviders(api) });
        const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
        const assign = vi.fn();
        vi.spyOn(window, 'location', 'get').mockReturnValue({ ...window.location, assign } as Location);

        await TestBed.inject(SessionActions).signOut();

        expect(assign).toHaveBeenCalledWith('https://example.com/logout');
        expect(navigate).not.toHaveBeenCalled();
    });

    it('keeps the configuration until the sign-in page has replaced the page on screen', async () => {
        vi.stubGlobal('caches', new FakeCaches());
        const api = mockApi();
        api.signOut.mockResolvedValue({} as Awaited<ReturnType<typeof api.signOut>>);
        TestBed.configureTestingModule({ providers: testProviders(api) });
        const config = await loadConfig(api);
        // The listing still on screen reads the page size (config.value) until the navigation has ended.
        let readWhileLeaving: unknown = null;
        vi.spyOn(TestBed.inject(Router), 'navigate').mockImplementation(async () => {
            try {
                readWhileLeaving = config.value.pageSize;
            } catch (error) {
                readWhileLeaving = error;
            }
            return true;
        });

        await TestBed.inject(SessionActions).signOut();

        expect(readWhileLeaving).toBe(fakeConfig().pageSize);
        expect(config.config()).toBeNull();
    });

    it('keeps the configuration while a page with unsaved changes stays', async () => {
        vi.stubGlobal('caches', new FakeCaches());
        const api = mockApi();
        api.signOut.mockResolvedValue({} as Awaited<ReturnType<typeof api.signOut>>);
        TestBed.configureTestingModule({ providers: testProviders(api) });
        const config = await loadConfig(api);
        vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(false);

        await TestBed.inject(SessionActions).signOut();

        expect(config.config()).not.toBeNull();
    });
});
