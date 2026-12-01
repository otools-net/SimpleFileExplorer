import { actionAtLevel } from './group-actions';

describe('actionAtLevel', () => {
    it("keeps only the browser's own actions in a user's preferences", () => {
        expect(actionAtLevel('user', 'browserTheme')).toBe('browserTheme');
        expect(actionAtLevel('user', 'clearSearchHistory')).toBe('clearSearchHistory');
        expect(actionAtLevel('user', 'clearHistory')).toBeNull();
        expect(actionAtLevel('user', 'trickplayStatus')).toBeNull();
        expect(actionAtLevel('user', undefined)).toBeNull();
    });

    it('keeps every action at the other levels', () => {
        expect(actionAtLevel('tenant', 'clearHistory')).toBe('clearHistory');
        expect(actionAtLevel('server', 'trickplayStatus')).toBe('trickplayStatus');
        expect(actionAtLevel('environment', 'browserTheme')).toBe('browserTheme');
        expect(actionAtLevel('tenant', undefined)).toBeUndefined();
    });
});
