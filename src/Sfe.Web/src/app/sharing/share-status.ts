import { formatDate, formatSize } from '../core/format';
import { icu } from '../core/i18n/icu';
import { baseName } from '../core/paths';
import { PublicShareInfo } from './share.models';

/**
 * What a link gives, as its lists name it: its title, else its file, folder or collection's name, else its count of
 * items.
 */
export function shareName(share: PublicShareInfo): string {
    if (share.label) return share.label;
    if (share.kind === 'collection') return share.collectionName ?? $localize`A collection`;
    if (share.path) return baseName(share.path) || share.path;
    return icu($localize`{count, plural, one {# item} other {# items}}`, { count: share.itemCount });
}

/** Where the shared file or folder is, or how many items a link of chosen items gives. */
export function shareWhere(share: PublicShareInfo): string {
    if (share.path !== null) return share.path;
    if (share.kind === 'collection')
        return share.collectionName
            ? $localize`The collection “${share.collectionName}:name:”`
            : $localize`A collection that is no longer there`;
    return icu($localize`{count, plural, one {# chosen item} other {# chosen items}}`, { count: share.itemCount });
}

/** The status shown for a link: `paused` when it would work but its space's public links are off. */
export type ShownStatus = 'working' | 'paused' | 'expired' | 'ended';

export function shownStatus(share: PublicShareInfo, spaceOn: boolean): ShownStatus {
    return share.status === 'working' && !spaceOn ? 'paused' : share.status;
}

/** Where a link stands, said in a sentence. */
export function statusText(share: PublicShareInfo, spaceOn: boolean): string {
    switch (shownStatus(share, spaceOn)) {
        case 'working':
            return share.expires
                ? $localize`Works until ${formatDate(share.expires)}:date:.`
                : $localize`Works with no end date.`;
        case 'paused':
            return $localize`Paused, because public links are off in this space.`;
        case 'expired':
            return $localize`Expired on ${formatDate(share.expires ?? share.created)}:date:.`;
        case 'ended':
            return endedText(share);
    }
}

function endedText(share: PublicShareInfo): string {
    switch (share.endReason) {
        case 'deleted':
            return $localize`Ended, because what it shared was deleted.`;
        case 'missing':
            return $localize`Ended, because what it shared can't be found any more.`;
        default:
            return $localize`Ended.`;
    }
}

/**
 * How often a link was opened and its files downloaded, with the limit when it has one; for a link that receives
 * files, the files it received and its total.
 */
export function countsText(share: PublicShareInfo): string {
    const opens = icu($localize`{count, plural, =0 {Never opened} one {Opened once} other {Opened # times}}`, {
        count: share.openCount,
    });
    if (share.kind === 'drop') return `${opens} · ${receivedText(share)}`;
    const downloads =
        share.downloadLimit === null
            ? icu($localize`{count, plural, one {# download} other {# downloads}}`, { count: share.downloadCount })
            : icu($localize`{count, plural, other {# of {limit} downloads}}`, {
                  count: share.downloadCount,
                  limit: share.downloadLimit,
              });
    return `${opens} · ${downloads}`;
}

/** The files that a link that receives files received, their size and the link's total. */
export function receivedText(share: PublicShareInfo): string {
    const files = share.droppedFiles ?? 0;
    const size = formatSize(share.droppedBytes ?? 0);
    const total = formatSize(share.dropLimit ?? 0);
    return icu(
        $localize`{count, plural, =0 {No file received yet ({total} allowed)} one {# file received ({size} of \
{total} allowed)} other {# files received ({size} of {total} allowed)}}`,
        { count: files, size, total },
    );
}
