import { formatDate, formatSize } from '../core/format';
import { icu } from '../core/i18n/icu';
import { SimilarPictureResults } from './tracking.models';
import { StatusText } from './tracking-texts';

/** The summary of the similar pictures panel, from the last answer (null while it loads). */
export function similarPicturesStatus(result: SimilarPictureResults | null, failure: string | null): StatusText {
    if (failure)
        return {
            state: 'unavailable',
            text: $localize`Could not read the similar pictures: ${failure}:reason:`,
            detail: '',
        };
    if (!result) return { state: null, text: '…', detail: '' };
    const { status: run, summary } = result;
    const running = run.state === 'running';
    const parts = [
        summary && comparedCount(summary.compared, summary.waiting),
        summary && $localize`Pictures are listed when they are at least ${summary.minimumPercent}:percent:% alike.`,
        run.state === 'cancelled' &&
            $localize`The last comparison was cancelled: these are the groups of the one before.`,
        !!summary &&
            run.state === 'completed' &&
            !!run.finished &&
            $localize`Compared ${formatDate(run.finished)}:date:.`,
        !result.thumbnailsAvailable &&
            $localize`Thumbnails are turned off or ffmpeg can't be found, so pictures get no new fingerprints.`,
    ];
    return {
        state: running ? 'running' : run.state === 'failed' ? 'unavailable' : summary?.groups ? 'found' : 'idle',
        text: similarPicturesText(result),
        detail: parts.filter(Boolean).join(' '),
    };
}

function similarPicturesText(result: SimilarPictureResults): string {
    const { status: run, summary } = result;
    if (run.state === 'running')
        return run.total
            ? icu(
                  $localize`Comparing pictures… {checked, number} of \
{total, plural, one {# picture} other {# pictures}} read.`,
                  { checked: run.checked, total: run.total },
              )
            : $localize`Comparing pictures…`;
    if (run.state === 'failed') return $localize`The comparison failed: ${run.message ?? ''}:reason:`;
    if (!summary) return $localize`The pictures have not been compared since SFE started.`;
    const where = result.path ? $localize`with a picture in “${result.path}:folder:”` : $localize`in the library`;
    return summary.groups
        ? icu(
              $localize`{groups, plural, one {# group of similar pictures {where}: {size} more than the biggest \
of each.} other {# groups of similar pictures {where}: {size} more than the biggest of each.}}`,
              { groups: summary.groups, where, size: formatSize(summary.wastedBytes) },
          )
        : $localize`No similar pictures ${where}:where:.`;
}

/** How many pictures the last comparison took in, and how many were still waiting for their fingerprint. */
function comparedCount(compared: number, waiting: number): string {
    const count = icu($localize`{compared, plural, one {# picture was compared.} other {# pictures were compared.}}`, {
        compared,
    });
    if (!waiting) return count;
    const left = icu(
        $localize`{waiting, plural, one {# picture had no fingerprint yet.} other {# pictures had no fingerprint \
yet.}} SFE makes the fingerprints in the background, from the thumbnails.`,
        { waiting },
    );
    return `${count} ${left}`;
}

/** The line under a list of pictures cut short: "And 3 more pictures." */
export function morePictures(count: number): string {
    return icu($localize`{count, plural, one {And # more picture.} other {And # more pictures.}}`, { count });
}
