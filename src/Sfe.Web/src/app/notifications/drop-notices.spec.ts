import { dropMessage } from './drop-notices';

describe('dropMessage', () => {
    it('names the link by its title, else its folder, with the count of files', () => {
        expect(dropMessage({ id: 1, label: 'Wedding', path: 'Photos/2026', files: 3, lastDropped: null })).toBe(
            '3 files arrived through the link “Wedding”.',
        );
        expect(dropMessage({ id: 1, label: null, path: 'Photos/Inbox', files: 1, lastDropped: null })).toBe(
            '1 file arrived through the link “Inbox”.',
        );
    });
});
