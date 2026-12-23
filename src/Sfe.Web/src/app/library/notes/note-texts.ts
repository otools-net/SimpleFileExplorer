import { formatDate } from '../../core/format';
import { FileNote } from '../../core/models/models';

/** Who wrote a description and when: "Written by Ana on 7 Dec 2026, 10:30." */
export function noteByline(note: FileNote): string {
    const date = formatDate(note.updatedAt);
    if (!date) return '';
    return note.author
        ? $localize`Written by ${note.author}:author: on ${date}:date:.`
        : $localize`Written on ${date}:date:.`;
}

/** How long the text being written is: "120 of 10,000 characters". */
export function noteLength(count: number, max: number): string {
    const written = count.toLocaleString();
    const most = max.toLocaleString();
    return $localize`${written}:count: of ${most}:max: characters`;
}

/** Why a description can't be saved as it is: too long. */
export function noteTooLong(max: number): string {
    const count = max.toLocaleString();
    return $localize`A description can hold at most ${count}:max: characters. Make the text shorter to save it.`;
}

/** Saving failed. */
export function noteSaveFailed(message: string): string {
    return $localize`Could not save the description: ${message}:reason:`;
}

/** Reading failed. */
export function noteLoadFailed(message: string): string {
    return $localize`Could not read the description: ${message}:reason:`;
}
