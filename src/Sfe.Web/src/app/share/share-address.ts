/** The share page's route (`<app>/share#<token>`), one level deep as every page (app.routes.ts). */
export const SHARE_ROUTE = 'share';

/**
 * This tab shows the page that people without an account open from a share link: the root keeps the app's sign-in
 * notices, shortcut sheet and command palette off there. Read from the address, as the app's base is (also under a
 * virtual directory).
 */
export function isSharePage(location: Pick<Location, 'pathname'> = window.location, base = document.baseURI): boolean {
    return location.pathname === new URL(SHARE_ROUTE, base).pathname;
}

/**
 * The token of a share link: the fragment after `share#` (43 characters of base64url). The fragment never reaches the
 * server, nor logs, nor `Referer`; null when it holds no token.
 */
export function shareTokenOf(hash: string): string | null {
    const token = hash.replace(/^#/, '').trim();
    return /^[A-Za-z0-9_-]{43}$/.test(token) ? token : null;
}
