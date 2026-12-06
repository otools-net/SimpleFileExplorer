import { joinParts } from '../../core/format';
import { PhotoProperties } from '../file.models';

/*
 * The photo details of the properties sheet put into words: the date taken on the camera's clock, the camera, the
 * exposure and the place as coordinates (fully local: no map, no link to a map site).
 */

const TAKEN = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})/;
const takenFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'long', timeStyle: 'medium', timeZone: 'UTC' });
const numberFormat = new Intl.NumberFormat(undefined, { maximumFractionDigits: 1 });
const degreeFormat = new Intl.NumberFormat(undefined, { minimumFractionDigits: 5, maximumFractionDigits: 5 });

/**
 * "14 July 2024 at 10:30:15 (UTC+01:00)": the time that the camera's clock showed, never moved to the browser's
 * zone; the offset when the file says it.
 */
export function takenText(takenAt: string | null, offset: number | null): string {
    const match = takenAt ? TAKEN.exec(takenAt) : null;
    if (!match) return '';
    const [year, month, day, hours, minutes, seconds] = match.slice(1).map(Number);
    const date = new Date(0);
    date.setUTCFullYear(year, month - 1, day);
    date.setUTCHours(hours, minutes, seconds);
    const shown = takenFormat.format(date);
    return offset === null ? shown : `${shown} (${offsetText(offset)})`;
}

/** "UTC+01:00", "UTC−03:30", "UTC". */
export function offsetText(minutes: number): string {
    if (!minutes) return 'UTC';
    const sign = minutes > 0 ? '+' : '−';
    const total = Math.abs(minutes);
    return `UTC${sign}${String(Math.floor(total / 60)).padStart(2, '0')}:${String(total % 60).padStart(2, '0')}`;
}

/** "FUJIFILM X100V"; the make once when the model already starts with it ("Canon EOS 5D"). */
export function cameraText(make: string | null, model: string | null): string {
    if (make && model && model.toLowerCase().startsWith(make.toLowerCase())) return model;
    return joinParts([make, model], ' ');
}

/** "1/250 s · f/2.8 · 35 mm · ISO 3200": what the camera was set to, the parts that the file gives. */
export function exposureText(photo: PhotoProperties): string {
    const seconds = photo.exposureSeconds;
    const exposure =
        seconds === null || seconds <= 0
            ? null
            : seconds >= 1
              ? $localize`:an exposure time:${numberFormat.format(seconds)}:seconds: s`
              : $localize`:an exposure time:1/${Math.round(1 / seconds)}:fraction: s`;
    return joinParts([
        exposure,
        photo.fNumber ? `f/${numberFormat.format(photo.fNumber)}` : null,
        photo.focalLength ? $localize`:a focal length:${numberFormat.format(photo.focalLength)}:millimetres: mm` : null,
        photo.iso ? $localize`:a sensitivity:ISO ${photo.iso}:iso:` : null,
    ]);
}

/** "38.71400° N, 9.13933° W". */
export function placeText(latitude: number | null, longitude: number | null): string {
    if (latitude === null || longitude === null) return '';
    const north = latitude >= 0 ? $localize`:north, after a latitude:N` : $localize`:south, after a latitude:S`;
    const east = longitude >= 0 ? $localize`:east, after a longitude:E` : $localize`:west, after a longitude:W`;
    const [lat, long] = [latitude, longitude].map((degrees) => degreeFormat.format(Math.abs(degrees)));
    return `${lat}° ${north}, ${long}° ${east}`;
}

/** Whether the file or the index says anything at all. */
export function hasDetails(photo: PhotoProperties): boolean {
    return Boolean(
        photo.takenAt ||
        photo.cameraMake ||
        photo.cameraModel ||
        photo.lens ||
        exposureText(photo) ||
        photo.latitude !== null ||
        photo.title ||
        photo.keywords.length,
    );
}
