import { ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, signal } from '@angular/core';
import { formatElapsed } from '../../core/format';
import { visibleInterval } from '../../core/browser/visible-interval';
import { IconComponent } from '../../shared/icon.component';
import { keepListingInPlace } from './scan-panel-place';
import { describeScan, ScanService } from './scan.service';

/** The panel's title by the scan's state: of a folder (`path`), or of the whole library (null). */
const TITLES: Record<string, (path: string | null) => string> = {
    running: (path) => (path ? $localize`Scanning “${path}:folder:”…` : $localize`Scanning the library…`),
    completed: (path) =>
        path ? $localize`Scan of “${path}:folder:” finished` : $localize`Scan of the library finished`,
    cancelled: (path) =>
        path ? $localize`Scan of “${path}:folder:” cancelled` : $localize`Scan of the library cancelled`,
    failed: (path) => (path ? $localize`Scan of “${path}:folder:” failed` : $localize`Scan of the library failed`),
};

/** Progress of the scan under the top bar, then its result until dismissed. */
@Component({
    selector: 'sfe-scan-panel',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'scan-panel',
        'aria-live': 'polite',
        '[hidden]': '!scan.visible()',
        '[class.running]': 'scan.running()',
        '[class.failed]': 'scan.status()?.state === "failed"',
    },
    template: `
        @if (scan.status(); as status) {
            <div class="scan-bar"><span></span></div>
            <div class="scan-text">
                <strong>{{ title() }}</strong>
                <span class="scan-elapsed">{{ elapsed() }}</span>
                <span>{{ status.state === 'failed' && status.message ? status.message : describe(status) }}</span>
            </div>
            @if (scan.running()) {
                <button
                    type="button"
                    class="button small"
                    title="Stop the scan (asks first)."
                    i18n-title
                    (click)="scan.cancel()"
                    i18n
                >Cancel</button>
            } @else {
                <button
                    type="button"
                    class="icon-button ghost small"
                    aria-label="Dismiss"
                    i18n-aria-label
                    title="Hide this panel."
                    i18n-title
                    (click)="scan.dismiss()"
                ><svg sfeIcon="close"></svg></button>
            }
        }
    `,
})
export class ScanPanelComponent {
    protected readonly scan = inject(ScanService);
    protected readonly describe = describeScan;
    /** Ticks the elapsed time between polls, only while a scan runs and the page shows. */
    private readonly now = signal(Date.now());

    protected readonly title = computed(() => {
        const status = this.scan.status();
        return status ? (TITLES[status.state]?.(status.path || null) ?? '') : '';
    });
    protected readonly elapsed = computed(() => {
        const status = this.scan.status();
        if (!status?.startedAt) return '';
        const end = status.finishedAt ? Date.parse(status.finishedAt) : this.now();
        return formatElapsed((end - Date.parse(status.startedAt)) / 1000);
    });

    constructor() {
        effect((onCleanup) => {
            if (this.scan.running()) onCleanup(visibleInterval(() => this.now.set(Date.now()), 1000));
        });
        this.scan.watch();
        keepListingInPlace(inject(ElementRef<HTMLElement>).nativeElement, () => [
            this.scan.status(),
            this.scan.visible(),
        ]);
    }
}
