import { markWords, resultParams, searchAdmin } from './admin-search';
import { ADMIN_SECTIONS } from './admin-sections';
import { TABS } from '../settings/settings-schema';
import { WIZARDS } from '../wizards/wizard-registry';

const titles = (query: string) => searchAdmin(query, ADMIN_SECTIONS).map((result) => result.title);

describe('searchAdmin', () => {
    it('finds nothing without a word', () => {
        expect(searchAdmin('  ', ADMIN_SECTIONS)).toEqual([]);
    });

    it('finds every setting of the settings pages, where it is', () => {
        const keys = TABS.flatMap((tab) => tab.groups.flatMap((group) => group.fields.map((field) => field.key)));
        for (const key of keys)
            expect(searchAdmin(key, ADMIN_SECTIONS).some((result) => result.setting === key)).toBe(true);

        const [result] = searchAdmin('Pictures per folder', ADMIN_SECTIONS);
        expect(result).toMatchObject({ setting: 'browse.folderPictures', where: 'Interface › Browsing › Listings' });
        expect(result.section.id).toBe('interface');
        expect(result.subpage.id).toBe('browsing');

        expect(searchAdmin('streaming.quality', ADMIN_SECTIONS)[0]).toMatchObject({
            where: 'Playback › Streaming › Videos converted by the server',
        });
        expect(searchAdmin('video streams', ADMIN_SECTIONS)[0]).toMatchObject({
            title: 'Video streams',
            where: 'Playback',
        });
    });

    it('needs every word, in any case and with or without accents, and lists the titles holding them first', () => {
        // In descriptions only ("4 makes a 2×2 grid"), then in a title.
        expect(titles('2×2 GRID')).toEqual(['Pictures per folder']);
        expect(titles('pïctures fôlder')[0]).toBe('Pictures per folder');
        const found = titles('trickplay');
        expect(found[0]).toBe('Trickplay');
        expect(found.indexOf('Activity')).toBeGreaterThan(0);
    });

    it("finds words of a setting's longer explanation", () => {
        // Only in the help of Copy full paths ("For example D:\\Media\\Photos\\beach.jpg…").
        expect(titles('beach.jpg')).toContain('Copy full paths');
    });

    it('finds the choices of a list and the sections and sub-pages', () => {
        expect(searchAdmin('follow the device', ADMIN_SECTIONS).map((r) => r.setting)).toContain('appearance.theme');
        expect(searchAdmin('potplayer', ADMIN_SECTIONS).map((r) => r.setting)).toContain('player.externalPreset');
        const [moved] = searchAdmin('moved files', ADMIN_SECTIONS);
        expect(moved).toMatchObject({ title: 'Moved files', where: 'Duplicates & moves' });
        expect(moved.setting).toBeUndefined();
        expect(searchAdmin('my account', ADMIN_SECTIONS)[0]).toMatchObject({ title: 'My account', where: 'Account' });
    });

    it('finds a sub-page by its search words, never shown', () => {
        for (const query of ['2FA', 'totp', 'two-factor'])
            expect(searchAdmin(query, ADMIN_SECTIONS)[0]).toMatchObject({
                title: 'Second step at sign-in',
                where: 'My account',
                subpage: expect.objectContaining({ id: 'second-step' }),
            });
    });

    it("finds the account's own e-mail page by the words people type", () => {
        for (const query of ['email', 'mail address'])
            expect(searchAdmin(query, ADMIN_SECTIONS)).toContainEqual(
                expect.objectContaining({
                    title: 'E-mail',
                    where: 'My account',
                    subpage: expect.objectContaining({ id: 'email' }),
                }),
            );
    });

    it('only looks in the sections given', () => {
        const account = ADMIN_SECTIONS.filter((section) => section.id === 'account');
        expect(searchAdmin('resolution', account)).toEqual([]);
    });

    it('finds the wizards given by their words, under Wizards, when their section is shown', () => {
        const [found] = searchAdmin('visitors wizard', ADMIN_SECTIONS, WIZARDS);
        const account = ADMIN_SECTIONS.filter((section) => section.id === 'account');

        expect(found).toMatchObject({ wizard: 'new-space', title: 'New space', where: 'Wizards' });
        expect(found.section.id).toBe('access');
        expect(searchAdmin('new space', account, WIZARDS)).toEqual([]);
        expect(searchAdmin('visitors wizard', ADMIN_SECTIONS)).toEqual([]);
    });
});

describe('markWords', () => {
    it('marks each match of the words, accents and case aside', () => {
        expect(markWords('Thème du thème', ['theme'])).toEqual([
            { text: 'Thème', match: true },
            { text: ' du ', match: false },
            { text: 'thème', match: true },
        ]);
        expect(markWords('Largest page', [])).toEqual([{ text: 'Largest page', match: false }]);
    });
});

describe('resultParams', () => {
    it("opens a result at its sub-page, its section's first without a page, and a wizard on its own page", () => {
        const [listings] = searchAdmin('Pictures per folder', ADMIN_SECTIONS);
        const [playback] = searchAdmin('Playback', ADMIN_SECTIONS);
        const [wizard] = searchAdmin('visitors wizard', ADMIN_SECTIONS, WIZARDS);

        expect(resultParams(listings)).toEqual({ section: 'interface', page: 'browsing' });
        expect(resultParams(playback)).toEqual({ section: 'playback', page: null });
        expect(resultParams(wizard)).toEqual({ id: 'new-space' });
    });
});
