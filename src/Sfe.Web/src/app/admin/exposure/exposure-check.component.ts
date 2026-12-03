import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { IconComponent } from '../../shared/icon.component';
import type { ExposureReport } from '../admin.models';
import { EXPOSURE_HELP, exposureLines } from './exposure-texts';

/**
 * The exposure check on the administration overview (server administrators): what the server knows about how it is
 * exposed to the internet (`api/system/exposure`), each line with the setting that changes it, and the help. On an
 * External server a quiet "nothing found" when all is well; on a Local one, only when something was found.
 */
@Component({
    selector: 'sfe-exposure-check',
    imports: [IconComponent, RouterLink],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './exposure-check.component.html',
})
export class ExposureCheckComponent {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);

    /** The history state the administration page's links carry. */
    readonly state = input<Record<string, unknown>>({});

    private readonly report = signal<ExposureReport | null>(null);
    protected readonly help = EXPOSURE_HELP;

    protected readonly lines = computed(() => exposureLines(this.report()?.items ?? []));
    protected readonly shown = computed(
        () => this.report() !== null && (this.lines().length > 0 || this.config.config()?.mode === 'external'),
    );

    constructor() {
        // Server administrators only; a refusal or a server not answering leaves the overview as it was.
        if (!this.config.can('server.settings')) return;
        this.api.exposure().then(
            (report) => this.report.set(report),
            () => undefined,
        );
    }
}
