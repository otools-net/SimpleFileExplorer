import { icu } from '../core/i18n/icu';

/** How a link ends: kept as it is (changing a link), after a number of days, never, or at the end of a date. */
export type ExpiryChoice = 'keep' | 'never' | 'date' | `${number}`;

export interface ExpiryOption {
    value: ExpiryChoice;
    text: string;
}

const DAY = 86_400_000;

/** The lives offered, in days; the space's longest is added when it isn't one of them. */
const PRESETS = [1, 7, 30];

/** The life proposed for a new link (the owner's answer, 2026-12-06): 30 days, or less when the space says so. */
const PROPOSED = 30;

/** The days offered when the space allows links of at most `maxDays` (0: no limit). */
function presets(maxDays: number): number[] {
    if (maxDays <= 0) return PRESETS;
    const allowed = PRESETS.filter((days) => days <= maxDays);
    return allowed.includes(maxDays) ? allowed : [...allowed, maxDays];
}

/** The choices a space allows: the days, "Never" only without a longest life, a date always. */
export function expiryChoices(maxDays: number): ExpiryOption[] {
    const options: ExpiryOption[] = presets(maxDays).map((days) => ({
        value: `${days}`,
        text: icu($localize`{days, plural, one {In # day} other {In # days}}`, { days }),
    }));
    if (maxDays <= 0) options.push({ value: 'never', text: $localize`Never` });
    options.push({ value: 'date', text: $localize`On a date…` });
    return options;
}

/** The choice proposed for a new link: 30 days, or the space's longest life when it is shorter. */
export function proposedExpiry(maxDays: number): ExpiryChoice {
    return maxDays > 0 && maxDays < PROPOSED ? `${maxDays}` : `${PROPOSED}`;
}

/**
 * When the link ends, for the server (UTC): `now` plus the days chosen, or the end of the date chosen in this
 * browser's time; null for never; undefined to keep the end it has.
 */
export function expiryOf(choice: ExpiryChoice, date: string, now: Date): string | null | undefined {
    if (choice === 'keep') return undefined;
    if (choice === 'never') return null;
    if (choice === 'date') return endOfDay(date)?.toISOString() ?? undefined;
    return new Date(now.getTime() + Number(choice) * DAY).toISOString();
}

/** The last date that a link may end on (`yyyy-mm-dd`): its end of day within the longest life; null: any date. */
export function lastDate(maxDays: number, now: Date): string | null {
    if (maxDays <= 0) return null;
    const limit = new Date(now.getTime() + maxDays * DAY);
    const last = endOfDay(dateText(limit));
    return dateText(last && last <= limit ? limit : new Date(limit.getTime() - DAY));
}

/** Today, as a date field takes it (`yyyy-mm-dd`). */
export function today(now: Date): string {
    return dateText(now);
}

/** Why the date chosen can't end the link; null when it can. */
export function dateProblem(date: string, maxDays: number, now: Date): string | null {
    const end = endOfDay(date);
    if (!end) return $localize`Choose the date when the link stops working.`;
    if (end <= now) return $localize`Choose a date in the future.`;
    const last = lastDate(maxDays, now);
    if (last !== null && date > last)
        return icu(
            $localize`{days, plural, one {In this space, a link must stop working within # day.} \
other {In this space, a link must stop working within # days.}}`,
            { days: maxDays },
        );
    return null;
}

/** 23:59 on `date` (`yyyy-mm-dd`) in this browser's time; null when it isn't a date. */
function endOfDay(date: string): Date | null {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(date);
    if (!match) return null;
    const end = new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]), 23, 59, 0, 0);
    return Number.isNaN(end.getTime()) ? null : end;
}

function dateText(date: Date): string {
    const two = (value: number) => String(value).padStart(2, '0');
    return `${date.getFullYear()}-${two(date.getMonth() + 1)}-${two(date.getDate())}`;
}
