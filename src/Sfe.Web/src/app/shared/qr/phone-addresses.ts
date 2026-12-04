import type { ServerMode } from '../../core/models/access.models';

/** `GET api/system/addresses`: the origins phones on the local network may open (server administrators). */
export interface NetworkAddresses {
    addresses: string[];
    thisComputerOnly: boolean;
}

/**
 * Why no QR code is offered: a Local server answers its own computer only; the server listens on `localhost` only;
 * no address on the local network was found; the page's address is this computer's own (`localhost`), with no other
 * one known here.
 */
export type PhoneBlock = 'local-mode' | 'this-computer-only' | 'not-found' | 'loopback-page';

/** The addresses offered for the QR code (the first one shown at first), or why there is none. */
export interface PhoneChoice {
    addresses: string[];
    block: PhoneBlock | null;
}

/** `localhost`, 127.x.x.x or [::1]: an address that means "this computer" wherever it is opened. */
export function isLoopbackHost(hostname: string): boolean {
    const host = hostname.toLowerCase().replace(/^\[|\]$/g, '');
    return host === 'localhost' || host.endsWith('.localhost') || host === '::1' || /^127\.\d+\.\d+\.\d+$/.test(host);
}

/** The page's own address (`location.href`): continuing on a phone where this page is, unless it is loopback. */
export function pageChoice(page: URL): PhoneChoice {
    return isLoopbackHost(page.hostname)
        ? { addresses: [], block: 'loopback-page' }
        : { addresses: [page.href], block: null };
}

/**
 * The administration overview's choice: the app's address as the administrator opened it (`base`, the document's
 * base address, so the virtual directory is kept) when it isn't loopback; otherwise the server's addresses on the
 * local network (`server`, null when not readable), each with the app's path. A Local server answers this computer
 * only, so no phone can open it.
 */
export function adminChoice(base: URL, mode: ServerMode | undefined, server: NetworkAddresses | null): PhoneChoice {
    if (mode === 'local') return { addresses: [], block: 'local-mode' };
    if (!isLoopbackHost(base.hostname)) return { addresses: [base.href], block: null };
    if (!server) return { addresses: [], block: 'loopback-page' };
    if (server.addresses.length)
        return { addresses: server.addresses.map((origin) => origin + base.pathname), block: null };
    return { addresses: [], block: server.thisComputerOnly ? 'this-computer-only' : 'not-found' };
}
