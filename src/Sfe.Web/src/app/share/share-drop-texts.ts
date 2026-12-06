import { formatSize } from '../core/format';
import { icu } from '../core/i18n/icu';

/** The texts of a link that receives files, on the page that guests see (`ShareDropComponent`). */
export const dropTexts = {
    intro: (): string =>
        $localize`You can send files to the owner of this link. You can't see the files that are already there.`,
    maxFile: (size: string): string => $localize`Each file can be up to ${size}:size:.`,
    dropHere: (): string => $localize`Drop files here to send them`,
    orChoose: (): string => $localize`or choose them from your device.`,
    chooseHint: (): string => $localize`Choose files from your device to send them through this link.`,
    tooLarge: (name: string, max: number): string =>
        $localize`“${name}:name:” is larger than the ${formatSize(max)}:size: that a file can have on this link.`,
    linkGone: (): string => $localize`This link doesn't take files any more.`,
    notSent: (): string => $localize`The file couldn't be sent. Check your connection, then try again.`,
    sent: (count: number): string =>
        icu($localize`{count, plural, one {# file sent.} other {# files sent.}}`, { count }),
    stillSending: (): string =>
        $localize`Keep this page open until every file is sent. If you close it, the files that are not sent yet \
are lost.`,
    progress: (sent: string, size: string): string => $localize`${sent}:sent: of ${size}:size:`,
    stateDone: (): string => $localize`:a file sent through a link:Sent`,
    stateQueued: (): string => $localize`:a file waiting to be sent:Waiting`,
    stateCancelled: (): string => $localize`:a file the guest stopped sending:Cancelled`,
    cancelHint: (name: string): string => $localize`Stop sending “${name}:name:”.`,
    retryHint: (name: string): string => $localize`Send “${name}:name:” again.`,
    clearHint: (): string => $localize`Remove the files that are sent, failed or cancelled from this list.`,
};
