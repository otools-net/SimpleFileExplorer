import { icu } from '../../core/i18n/icu';
import { TimelineSection } from './timeline-layout';

/** Months and days on the camera's clock: built and shown as UTC, so the browser's zone never moves them. */
const monthFormat = new Intl.DateTimeFormat(undefined, { month: 'long', year: 'numeric', timeZone: 'UTC' });
const shortMonthFormat = new Intl.DateTimeFormat(undefined, { month: 'short', year: 'numeric', timeZone: 'UTC' });
const dayFormat = new Intl.DateTimeFormat(undefined, { weekday: 'short', day: 'numeric', timeZone: 'UTC' });
const longDayFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'full', timeZone: 'UTC' });

/** The heading of a section: its month ("July 2024"), or the files without a date. */
export function sectionTitle(section: TimelineSection): string {
    if (section.year === null || section.month === null) return $localize`Without a date taken`;
    return monthFormat.format(Date.UTC(section.year, section.month - 1, 1));
}

/** The short name of a section for the scrubber's bubble ("Jul 2024"). */
export function sectionShortTitle(section: TimelineSection): string {
    if (section.year === null || section.month === null) return $localize`:no date taken, short:No date`;
    return shortMonthFormat.format(Date.UTC(section.year, section.month - 1, 1));
}

/** How many pictures and videos a section holds ("52 pictures and videos"). */
export function sectionCount(count: number): string {
    return icu($localize`{count, plural, one {# picture or video} other {# pictures and videos}}`, { count });
}

/** The day on the first picture of a day ("Sun 14"); `day` is `2024-07-14`. */
export function dayLabel(day: string): string {
    return dayFormat.format(new Date(`${day}T00:00:00Z`));
}

/** The day said in full, for the hint of its label ("Sunday 14 July 2024"). */
export function dayTitle(day: string): string {
    return longDayFormat.format(new Date(`${day}T00:00:00Z`));
}
