import { adminChoice, isLoopbackHost, pageChoice } from './phone-addresses';

describe('Phone addresses', () => {
    const SERVER = { addresses: ['http://192.168.1.20:5000', 'http://10.0.0.5:5000'], thisComputerOnly: false };

    it('knows the addresses that mean this computer', () => {
        for (const host of ['localhost', 'LOCALHOST', 'sfe.localhost', '127.0.0.1', '127.1.2.3', '[::1]', '::1'])
            expect(isLoopbackHost(host), host).toBe(true);
        for (const host of ['nas', '192.168.1.20', '[fe80::1]', 'localhost.example', '128.0.0.1'])
            expect(isLoopbackHost(host), host).toBe(false);
    });

    it('offers the address the administrator opened SFE at when a phone can reach it', () => {
        const choice = adminChoice(new URL('http://nas:5000/sfe/'), 'external', SERVER);
        expect(choice).toEqual({ addresses: ['http://nas:5000/sfe/'], block: null });
    });

    it('offers the server addresses on the local network, with the app path, when opened at localhost', () => {
        const choice = adminChoice(new URL('http://localhost:5000/sfe/'), 'external', SERVER);
        expect(choice).toEqual({
            addresses: ['http://192.168.1.20:5000/sfe/', 'http://10.0.0.5:5000/sfe/'],
            block: null,
        });
    });

    it('gives no code for a Local server, whatever its addresses', () => {
        expect(adminChoice(new URL('http://localhost:5000/'), 'local', SERVER).block).toBe('local-mode');
        expect(adminChoice(new URL('http://nas:5000/'), 'local', SERVER).block).toBe('local-mode');
    });

    it('says why when the server listens on this computer only or no address was found', () => {
        const base = new URL('http://localhost:5000/');
        expect(adminChoice(base, 'external', { addresses: [], thisComputerOnly: true })).toEqual({
            addresses: [],
            block: 'this-computer-only',
        });
        expect(adminChoice(base, 'external', { addresses: [], thisComputerOnly: false }).block).toBe('not-found');
        // The server's addresses not read (no right to see them): the page's own address is the only one known.
        expect(adminChoice(base, 'external', null).block).toBe('loopback-page');
    });

    it("encodes the page's own address for the menu, never a loopback one", () => {
        const page = new URL('http://nas:5000/?path=Photos%2F2024');
        expect(pageChoice(page)).toEqual({ addresses: ['http://nas:5000/?path=Photos%2F2024'], block: null });
        expect(pageChoice(new URL('http://127.0.0.1:5000/')).block).toBe('loopback-page');
    });
});
