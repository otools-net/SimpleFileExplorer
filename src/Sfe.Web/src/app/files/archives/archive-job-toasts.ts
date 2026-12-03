import { inject } from '@angular/core';
import { baseName } from '../../core/paths';
import { ToastService } from '../../core/feedback/toast.service';
import { folderLink } from '../../library/library-route';
import { ListingStore } from '../../library/listing.store';
import { quoted } from '../file-dialog-texts';
import { FileJobView } from '../file.models';
import { openHint } from '../transfers/operations-texts';

/** An extraction that failed on its password, asked again with one (`FileTransfers`). */
export interface ExtractionRetry {
    can(job: FileJobView): boolean;
    run(job: FileJobView): void;
}

/**
 * What `FileTransfers` says when a zip or an extraction it follows ends: the toast of the zip made (shown in its
 * folder) or of what was extracted (opened), of a password to enter, or of the failure. Made in its injection context.
 */
export class ArchiveJobToasts {
    private readonly toasts = inject(ToastService);
    private readonly store = inject(ListingStore);

    constructor(private readonly retry: ExtractionRetry) {}

    /** A compression has ended: its toast says the ratio and shows the zip in its folder. */
    compressed(job: FileJobView, where: string): void {
        const result = job.results[0];
        if (job.state === 'cancelled') {
            this.toasts.show($localize`Stopped. No zip was made in ${where}:where:.`);
            return;
        }
        if (!result || result.status !== 'done' || !result.newPath) {
            this.toasts.error(result?.message ?? $localize`Could not make the zip.`, 8000);
            return;
        }
        const zip = result.newPath;
        const made = $localize`${quoted(baseName(zip))}:zip: made in ${where}:where:.`;
        this.toasts.success(`${made} ${result.message ?? ''}`.trim(), {
            timeout: 8000,
            actions: [
                {
                    label: $localize`Show`,
                    title: $localize`Show ${quoted(baseName(zip))}:zip: in its folder.`,
                    run: () => this.store.reveal(zip),
                },
            ],
        });
    }

    /** An extraction has ended: its toast opens what came out (the new folder, or the folder it went into). */
    extracted(job: FileJobView, where: string): void {
        const result = job.results[0];
        if (job.state === 'cancelled') {
            this.toasts.show($localize`Stopped. Nothing was extracted to ${where}:where:.`);
            return;
        }
        if (this.retry.can(job)) {
            const archive = quoted(baseName(result.path));
            const locked = $localize`Could not extract ${archive}:archive:: it is protected by a password.`;
            this.toasts.show(result.message ?? locked, {
                level: 'error',
                timeout: 12000,
                actions: [
                    {
                        label: $localize`Enter the password…`,
                        title: $localize`Extract it again, with its password.`,
                        run: () => this.retry.run(job),
                    },
                ],
            });
            return;
        }
        if (!result || result.status !== 'done') {
            this.toasts.error(
                result?.message ?? $localize`Could not extract ${quoted(baseName(job.target))}:archive:.`,
                8000,
            );
            return;
        }
        const opened = result.newPath && result.newPath !== job.target ? result.newPath : job.target;
        const into = baseName(opened) ? quoted(baseName(opened)) : where;
        const actions =
            opened !== this.store.route().path
                ? [
                      {
                          label: $localize`Open`,
                          title: openHint(into),
                          run: () => this.store.navigate({ path: opened }),
                          link: folderLink(opened, this.store.route().c ?? null),
                      },
                  ]
                : [];
        const extracted = $localize`${quoted(baseName(result.path))}:archive: extracted to ${into}:where:.`;
        this.toasts.success(`${extracted} ${result.message ?? ''}`.trim(), { timeout: 8000, actions });
    }
}
