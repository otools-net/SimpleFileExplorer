import { formatSize } from '../../core/format';
import { QuotaView } from '../access.models';

/*
 * What the storage limits' parts of Administration › Spaces & accounts share (agents/docs/features/quotas.md): limits
 * are typed in gigabytes and sent in megabytes.
 */

/** Megabytes in a gigabyte, as limits are typed. */
const MEGABYTES = 1024;

/** How an account's limit is chosen: the space's default, none at all, or its own. */
export type QuotaMode = 'default' | 'none' | 'own';

/** Gigabytes typed, as megabytes (null when not a number above 0). */
export function megabytesOf(gigabytes: string): number | null {
    const value = Number(gigabytes.replace(',', '.'));
    return Number.isFinite(value) && value > 0 ? Math.round(value * MEGABYTES) : null;
}

/** Megabytes as gigabytes to type again ('' for none). */
export function gigabytesOf(megabytes: number | null): string {
    return megabytes ? String(Math.round((megabytes / MEGABYTES) * 100) / 100) : '';
}

/** The mode of an account's own limit (null: the default, 0: none). */
export function modeOf(own: number | null): QuotaMode {
    return own === null ? 'default' : own === 0 ? 'none' : 'own';
}

/** "12 GB of 50 GB", "12 GB, no limit", or why nothing is counted: an account's line in the list. */
export function usageLine(view: QuotaView): string {
    if (view.home === null) return $localize`No home folder, so nothing is counted`;
    if (view.usedBytes === null) return $localize`Home folder not counted yet`;
    const used = formatSize(view.usedBytes);
    if (view.limitBytes === null) return $localize`Home folder: ${used}:used:, no limit`;
    return $localize`Home folder: ${used}:used: of ${formatSize(view.limitBytes)}:limit:`;
}

/** The home folder is at or over its limit. */
export function isFull(view: QuotaView): boolean {
    return view.limitBytes !== null && (view.usedBytes ?? 0) >= view.limitBytes;
}
