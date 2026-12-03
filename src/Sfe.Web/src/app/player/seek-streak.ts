/** Further taps or keys within this delay add another step to a run of seeks. */
const STREAK_MS = 700;

/** A run of seeks one way: `total` seconds so far, going on while it is before `until`. */
export interface SeekStreak {
    direction: number;
    total: number;
    until: number;
}

/** `streak` is a run of seeks in `direction` still going on at `now`. */
export function inStreak(streak: SeekStreak | null, direction: number, now: number): streak is SeekStreak {
    return streak !== null && streak.direction === direction && now < streak.until;
}

/** One more seek of `step` seconds in `direction` at `now`: added to the run going on that way, else a new run. */
export function nextStreak(streak: SeekStreak | null, direction: number, step: number, now: number): SeekStreak {
    const total = inStreak(streak, direction, now) ? streak.total + step : step;
    return { direction, total, until: now + STREAK_MS };
}
