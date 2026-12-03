import { invalidNumbers, storedValue } from './setting-values';
import { SettingField } from './settings-schema';

const field = (type: string, extra: object = {}) => ({ key: 'k', label: '', hint: '', type, ...extra }) as SettingField;

describe('storedValue', () => {
    it('stores each kind of control as the server reads it', () => {
        expect(storedValue(field('checkbox'), '')).toBe(false);
        expect(storedValue(field('number', { min: 0, max: 9 }), ' 7 ')).toBe(7);
        expect(storedValue(field('number', { min: 0, max: 9 }), ' ')).toBeNaN();
        expect(storedValue(field('select', { options: [], numeric: true }), '3')).toBe(3);
        expect(storedValue(field('select', { options: [] }), ' a ')).toBe('a');
        expect(storedValue(field('list'), ' a \n\n b ')).toEqual(['a', 'b']);
        expect(storedValue(field('multi-select', { options: [] }), 'a\nb')).toEqual(['a', 'b']);
        expect(storedValue(field('extensions'), '.mp4, mkv  avi')).toEqual(['.mp4', 'mkv', 'avi']);
        expect(storedValue(field('text'), '  ')).toBeNull();
    });
});

describe('invalidNumbers', () => {
    it('names the numbers that are not whole, or empty; null when all are', () => {
        const fields = new Map([
            ['a', field('number', { key: 'a', min: 0, max: 9 })],
            ['b', field('number', { key: 'b', min: 0, max: 9 })],
            ['t', field('text', { key: 't' })],
        ]);

        expect(invalidNumbers({ a: '1.5', b: '', t: 'x', unknown: '?' }, fields)).toEqual({
            a: ['Enter a whole number.'],
            b: ['Enter a whole number.'],
        });
        expect(invalidNumbers({ a: '4', t: '' }, fields)).toBeNull();
    });
});
