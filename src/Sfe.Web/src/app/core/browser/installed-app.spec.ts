import { addsToHomeScreen, installPrompt, promptInstall, registerWorker, watchInstallPrompt } from './installed-app';

describe('installed app', () => {
    afterEach(() => installPrompt.set(null));

    it("keeps the browser's offer to install for the menu, until it is used", async () => {
        const target = new EventTarget() as Window;
        watchInstallPrompt(target);
        const offer = Object.assign(new Event('beforeinstallprompt', { cancelable: true }), {
            prompt: vi.fn(() => Promise.resolve()),
        });

        target.dispatchEvent(offer);
        expect(offer.defaultPrevented).toBe(true);
        expect(installPrompt()).toBe(offer);

        await promptInstall();
        expect(offer.prompt).toHaveBeenCalledOnce();
        expect(installPrompt()).toBeNull();
    });

    it('forgets the offer once SFE is installed', () => {
        const target = new EventTarget() as Window;
        watchInstallPrompt(target);
        target.dispatchEvent(Object.assign(new Event('beforeinstallprompt'), { prompt: () => Promise.resolve() }));
        target.dispatchEvent(new Event('appinstalled'));
        expect(installPrompt()).toBeNull();
    });

    it('tells Safari on an iPhone or an iPad apart, unless SFE was opened from the home screen', () => {
        const nav = (userAgent: string, maxTouchPoints = 0, standalone = false) =>
            ({ userAgent, maxTouchPoints, standalone }) as unknown as Navigator;
        expect(addsToHomeScreen(nav('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) Safari'))).toBe(true);
        expect(addsToHomeScreen(nav('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) Safari', 5))).toBe(true);
        expect(addsToHomeScreen(nav('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) Safari'))).toBe(false);
        expect(addsToHomeScreen(nav('Mozilla/5.0 (Linux; Android 15; Pixel 7) Chrome/140'))).toBe(false);
        expect(addsToHomeScreen(nav('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)', 5, true))).toBe(false);
    });

    it('registers the worker next to the page, only where the browser allows one', async () => {
        const register = vi.fn(() => Promise.reject(new Error('refused')));
        const nav = { serviceWorker: { register } } as unknown as Navigator;

        registerWorker(nav, false);
        expect(register).not.toHaveBeenCalled();
        registerWorker({} as Navigator, true);

        registerWorker(nav, true);
        expect(register).toHaveBeenCalledWith('sw.js', { scope: './', updateViaCache: 'none' });
        // A refusal says nothing.
        await Promise.resolve();
    });
});
