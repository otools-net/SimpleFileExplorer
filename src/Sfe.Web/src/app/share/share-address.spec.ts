import { isSharePage, shareTokenOf } from './share-address';

const TOKEN = 'abcdefghijk' + 'ABCDEFGHIJKLMNOPQRSTUVWXYZ012_-9';

describe('share address', () => {
    it('knows the share page at the app root and under a virtual directory', () => {
        expect(isSharePage({ pathname: '/share' }, 'http://host/')).toBe(true);
        expect(isSharePage({ pathname: '/sfe/share' }, 'http://host/sfe/')).toBe(true);
        expect(isSharePage({ pathname: '/' }, 'http://host/')).toBe(false);
        expect(isSharePage({ pathname: '/share' }, 'http://host/sfe/')).toBe(false);
        expect(isSharePage({ pathname: '/player' }, 'http://host/')).toBe(false);
    });

    it('reads the token of a link from the fragment, with or without its #', () => {
        expect(TOKEN).toHaveLength(43);
        expect(shareTokenOf(`#${TOKEN}`)).toBe(TOKEN);
        expect(shareTokenOf(TOKEN)).toBe(TOKEN);
    });

    it('finds no token in a fragment that is too short, too long or holds other characters', () => {
        expect(shareTokenOf('')).toBeNull();
        expect(shareTokenOf('#abc')).toBeNull();
        expect(shareTokenOf(`#${TOKEN}x`)).toBeNull();
        expect(shareTokenOf(`#${TOKEN.slice(0, 42)}+`)).toBeNull();
    });
});
