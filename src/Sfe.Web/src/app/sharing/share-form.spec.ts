import { dateProblem, expiryChoices, expiryOf, lastDate, proposedExpiry } from './share-expiry';
import { formOf, formProblem, inputOf, newForm, ShareForm, ShareFormContext, updateOf } from './share-form';
import { SharesConfig } from './share.models';
import { share } from '../../testing/shares';

const NOW = new Date(2026, 11, 6, 10, 0, 0);
const OPEN: SharesConfig = { on: true, maxDays: 0, requirePassword: false, maxItems: 1000 };

function context(overrides: Partial<ShareFormContext> = {}): ShareFormContext {
    return { rules: OPEN, editing: null, items: 1, now: NOW, ...overrides };
}

function form(overrides: Partial<ShareForm> = {}): ShareForm {
    return { ...newForm('30'), ...overrides };
}

describe('When a link stops working', () => {
    it('offers 1, 7 and 30 days, never and a date when the space sets no longest life', () => {
        expect(expiryChoices(0).map((choice) => choice.value)).toEqual(['1', '7', '30', 'never', 'date']);
        expect(expiryChoices(0)[2].text).toBe('In 30 days');
        expect(proposedExpiry(0)).toBe('30');
    });

    it('offers only what the space allows, its longest life too, and proposes 30 days or less', () => {
        expect(expiryChoices(14).map((choice) => choice.value)).toEqual(['1', '7', '14', 'date']);
        expect(expiryChoices(90).map((choice) => choice.value)).toEqual(['1', '7', '30', '90', 'date']);
        expect(proposedExpiry(14)).toBe('14');
        expect(proposedExpiry(90)).toBe('30');
    });

    it('ends after the days chosen, never, or at the end of the date chosen', () => {
        expect(expiryOf('7', '', NOW)).toBe(new Date(2026, 11, 13, 10, 0, 0).toISOString());
        expect(expiryOf('never', '', NOW)).toBeNull();
        expect(expiryOf('keep', '', NOW)).toBeUndefined();
        expect(expiryOf('date', '2026-12-24', NOW)).toBe(new Date(2026, 11, 24, 23, 59, 0).toISOString());
    });

    it('allows dates within the longest life only', () => {
        expect(lastDate(0, NOW)).toBeNull();
        // Ten days from 10:00 is the 16th at 10:00: the 16th's end of day is later, so the 15th is the last day.
        expect(lastDate(10, NOW)).toBe('2026-12-15');
        expect(dateProblem('2026-12-15', 10, NOW)).toBeNull();
        expect(dateProblem('2026-12-16', 10, NOW)).toBe('In this space, a link must stop working within 10 days.');
        expect(dateProblem('2026-12-05', 0, NOW)).toBe('Choose a date in the future.');
        expect(dateProblem('', 0, NOW)).toBe('Choose the date when the link stops working.');
    });
});

describe('The share form', () => {
    it('accepts the proposed values', () => {
        expect(formProblem(form(), context())).toBeNull();
    });

    it('checks the title, the password, the download limit and the date', () => {
        expect(formProblem(form({ label: 'x'.repeat(201) }), context())).toContain('at most 200 characters');
        expect(formProblem(form({ password: 'short' }), context())).toContain('at least 8 characters');
        expect(formProblem(form({ limitDownloads: true, downloadLimit: 0 }), context())).toContain('1 or more');
        expect(formProblem(form({ expiry: 'date', date: '2026-12-01' }), context())).toContain('in the future');
    });

    it('asks for a password when the space requires one, unless the link keeps its own', () => {
        const rules = { ...OPEN, requirePassword: true };
        expect(formProblem(form(), context({ rules }))).toBe('In this space, every link needs a password.');
        expect(formProblem(form({ password: 'blue-river-7' }), context({ rules }))).toBeNull();
        const editing = share({ hasPassword: true });
        expect(formProblem(formOf(editing), context({ rules, editing }))).toBeNull();
    });

    it("refuses more items than the space's links may give", () => {
        const rules = { ...OPEN, maxItems: 2 };
        expect(formProblem(form(), context({ rules, items: 3 }))).toBe(
            'A link can give at most 2 items. Select fewer items.',
        );
    });

    it('sends the options of a new link', () => {
        const input = inputOf(form({ label: ' Trip ', password: 'blue-river-7', limitDownloads: true }), NOW);
        expect(input).toEqual({
            label: 'Trip',
            expires: new Date(2027, 0, 5, 10, 0, 0).toISOString(),
            password: 'blue-river-7',
            allowDownload: true,
            showSubfolders: true,
            downloadLimit: 10,
            uploadOnly: false,
            dropLimit: null,
            dropFileLimit: null,
        });
        expect(inputOf(form({ expiry: 'never' }), NOW)).toMatchObject({ expires: null, downloadLimit: null });
    });

    it('sends what changes of a link: the end and the password only when changed', () => {
        const editing = share({ hasPassword: true, downloadLimit: 5 });
        expect(updateOf(formOf(editing), NOW)).toEqual({
            label: '',
            allowDownload: true,
            showSubfolders: true,
            newAddress: false,
            downloadLimit: 5,
        });
        const changed = { ...formOf(editing), expiry: 'never' as const, removePassword: true, limitDownloads: false };
        expect(updateOf(changed, NOW)).toMatchObject({ noExpiry: true, removePassword: true, noDownloadLimit: true });
    });
});

describe('A link that receives files', () => {
    const MB = 1024 * 1024;

    it("proposes 1 GB in all, or the space's maximum when it is smaller", () => {
        expect(newForm('30').dropMegabytes).toBe(1024);
        expect(newForm('30', '', 500).dropMegabytes).toBe(500);
        expect(newForm('30', '', 0).dropMegabytes).toBe(1024);
    });

    it('checks the total against the space and the largest file against the total', () => {
        const rules = { ...OPEN, maxDropMegabytes: 2048 };
        expect(formProblem(form({ uploadOnly: true }), context({ rules }))).toBeNull();
        expect(formProblem(form({ uploadOnly: true, dropMegabytes: 0 }), context())).toContain('1 MB or more');
        expect(formProblem(form({ uploadOnly: true, dropMegabytes: 4096 }), context({ rules }))).toContain('2048');
        const file = form({ uploadOnly: true, dropMegabytes: 10, limitFileSize: true, fileMegabytes: 11 });
        expect(formProblem(file, context())).toContain("can't be more than the total");
    });

    it('sends its sizes in bytes, and keeps them out of a reading link', () => {
        const drop = form({ uploadOnly: true, dropMegabytes: 10, limitFileSize: true, fileMegabytes: 2 });
        expect(inputOf(drop, NOW)).toMatchObject({ uploadOnly: true, dropLimit: 10 * MB, dropFileLimit: 2 * MB });
        expect(inputOf(form({ dropMegabytes: 10 }), NOW)).toMatchObject({ dropLimit: null, dropFileLimit: null });
    });

    it('changes its sizes, and drops the largest file when it is no longer limited', () => {
        const editing = share({ kind: 'drop', dropLimit: 50 * MB, dropFileLimit: 5 * MB });
        const kept = formOf(editing);
        expect(kept).toMatchObject({ uploadOnly: true, dropMegabytes: 50, limitFileSize: true, fileMegabytes: 5 });
        expect(updateOf(kept, NOW)).toMatchObject({ dropLimit: 50 * MB, dropFileLimit: 5 * MB });
        expect(updateOf({ ...kept, limitFileSize: false }, NOW)).toMatchObject({ noDropFileLimit: true });
        expect(updateOf(kept, NOW).downloadLimit).toBeUndefined();
    });
});
