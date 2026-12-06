import { LibraryItem } from '../../core/models/models';

/** The dated pictures and videos of one month (`GET api/timeline`). */
export interface TimelineMonth {
    year: number;
    /** 1 to 12. */
    month: number;
    count: number;
    /** The search's `after` (sort `taken`, newest first) whose first page starts with this month. */
    after: string;
}

/** `GET api/timeline`: the pictures and videos of a folder (or a search) counted per month taken, newest first. */
export interface TimelineBuckets {
    months: TimelineMonth[];
    /** How many have no date taken: they come after the dated ones. */
    undated: number;
    /** The search's `after` whose first page starts with the files without a date. */
    undatedAfter: string;
}

/** The pictures and videos of one earlier year taken on the day asked about. */
export interface OnThisDayYear {
    year: number;
    count: number;
    /** The first of them in the order they were taken (the server's cap per year). */
    items: LibraryItem[];
}

/** `GET api/timeline/on-this-day`: the earlier years that have pictures of the day, newest first. */
export interface OnThisDay {
    month: number;
    day: number;
    years: OnThisDayYear[];
}
