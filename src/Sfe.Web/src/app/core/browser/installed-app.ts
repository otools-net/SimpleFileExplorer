import { signal } from '@angular/core';

/**
 * The installed app (agents/docs/features/pwa.md): the service worker registered at start, and the browser's offer
 * to install SFE (Chromium's `beforeinstallprompt`), kept for the ⋮ menu's "Install SFE". Safari on an iPhone or an
 * iPad has no such offer: the menu explains its Add to Home Screen instead.
 */

/** Chromium's install prompt (not in TypeScript's DOM types). */
export interface InstallPromptEvent extends Event {
    prompt(): Promise<unknown>;
}

/** The browser's offer to install SFE, until it is used or SFE is installed; null when there is none. */
export const installPrompt = signal<InstallPromptEvent | null>(null);

/** Keeps the browser's offer to install SFE for the ⋮ menu, from the page's start (it comes once, early). */
export function watchInstallPrompt(target: Window = window): void {
    target.addEventListener('beforeinstallprompt', (event) => {
        // The menu offers it: no mini bar of the browser's own.
        event.preventDefault();
        installPrompt.set(event as InstallPromptEvent);
    });
    target.addEventListener('appinstalled', () => installPrompt.set(null));
}

/** Shows the browser's install dialog; the offer is used up whatever the answer. */
export async function promptInstall(): Promise<void> {
    const prompt = installPrompt();
    if (!prompt) return;
    installPrompt.set(null);
    await prompt.prompt();
}

/** Safari on an iPhone or an iPad (an iPad says it is a Mac with a touch screen), not opened from the home screen. */
export function addsToHomeScreen(nav: Navigator = navigator): boolean {
    const ios = /iPhone|iPad|iPod/.test(nav.userAgent) || (/Macintosh/.test(nav.userAgent) && nav.maxTouchPoints > 1);
    return ios && !(nav as Navigator & { standalone?: boolean }).standalone;
}

/**
 * Registers the service worker (`sw.js`, next to index.html: its scope is the app, virtual directory included). Only
 * where the browser allows one (https, or this computer); a browser refusing it (a private window, a policy) leaves
 * the app as it was, without a word.
 */
export function registerWorker(nav: Navigator = navigator, secure = window.isSecureContext): void {
    if (!secure || !('serviceWorker' in nav)) return;
    nav.serviceWorker.register('sw.js', { scope: './', updateViaCache: 'none' }).catch(() => undefined);
}
