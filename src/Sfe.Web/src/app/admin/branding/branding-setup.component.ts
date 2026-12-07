import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { Api, ApiError } from '../../core/api/api.service';
import { BrandingPicture } from '../../core/branding/branding.models';
import { Branding } from '../../core/branding/branding.service';
import { ToastService } from '../../core/feedback/toast.service';
import { SettingsForm } from '../../settings/settings-form.service';
import { whileBusy } from '../../shared/busy.directive';
import { valueOf } from '../../shared/events';
import { accentShades } from './accent-shades';

/** SFE's own accent (styles/base/colors.css, dark theme): what the colour picker shows when none is chosen. */
const OWN_ACCENT = '#f5b544';
/** The types a picture may have; the server checks the file's first bytes again. */
export const PICTURE_TYPES = 'image/png,image/jpeg,image/webp';

/**
 * Administration › Interface › Branding, under the settings (agents/docs/features/branding.md): a colour picker
 * filling the accent's field and a preview of each theme's shade, and the logo and sign-in picture, sent and removed
 * here. Once the settings are saved, the app's name and colour follow at once (`Branding.refresh`).
 */
@Component({
    selector: 'sfe-branding-setup',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'branding-setup settings-form' },
    templateUrl: './branding-setup.component.html',
    styleUrl: '../../../styles/branding.css',
})
export class BrandingSetupComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);
    private readonly form = inject(SettingsForm);
    protected readonly branding = inject(Branding);

    protected readonly busy = signal(false);
    protected readonly errors = signal<Partial<Record<BrandingPicture, string>>>({});
    protected readonly pictureTypes = PICTURE_TYPES;
    /** The two pictures, each with its section's texts. */
    protected readonly pictures = [
        {
            kind: 'logo',
            title: $localize`Logo`,
            hint: $localize`The logo replaces SFE's folder in the top bar and on the sign-in page. Use a PNG, JPEG or \
WebP picture of up to 1 MB. A square or wide picture with a transparent background looks best.`,
            link: this.branding.logo,
        },
        {
            kind: 'background',
            title: $localize`Sign-in picture`,
            hint: $localize`This picture fills the page behind the sign-in form. Use a PNG, JPEG or WebP picture of \
up to 10 MB.`,
            link: this.branding.background,
        },
    ] as const;

    /** The colour typed or picked, saved or not. */
    protected readonly chosen = computed(() => String(this.form.control('branding.accent') ?? '').trim());
    protected readonly shades = computed(() => accentShades(this.chosen()));
    protected readonly pickerValue = computed(() => this.shades()?.chosen ?? OWN_ACCENT);

    constructor() {
        // Once saved (nothing left unsaved), the app shows the new name and colour.
        effect(() => {
            if (this.form.loaded() && !this.form.changed()) untracked(() => void this.branding.refresh());
        });
    }

    protected pick(event: Event): void {
        this.form.setControl('branding.accent', valueOf(event));
    }

    protected useOwnColour(): void {
        this.form.setControl('branding.accent', '');
    }

    protected async send(kind: BrandingPicture, event: Event): Promise<void> {
        const input = event.target as HTMLInputElement;
        const file = input.files?.[0];
        input.value = '';
        if (!file) return;
        await this.change(kind, () => this.api.setBrandingPicture(kind, file), SAVED[kind]);
    }

    protected async remove(kind: BrandingPicture): Promise<void> {
        await this.change(kind, () => this.api.removeBrandingPicture(kind), REMOVED[kind]);
    }

    private async change(kind: BrandingPicture, request: () => ReturnType<Api['branding']>, done: string) {
        this.errors.update((errors) => ({ ...errors, [kind]: undefined }));
        try {
            this.branding.show(await whileBusy(this.busy, request));
            this.toasts.show(done);
        } catch (error) {
            this.errors.update((errors) => ({ ...errors, [kind]: messageOf(error) }));
        }
    }
}

const SAVED: Record<BrandingPicture, string> = {
    logo: $localize`Logo saved.`,
    background: $localize`Sign-in picture saved.`,
};
const REMOVED: Record<BrandingPicture, string> = {
    logo: $localize`Logo removed. SFE's folder shows again.`,
    background: $localize`Sign-in picture removed.`,
};

function messageOf(error: unknown): string {
    return error instanceof ApiError && error.errors
        ? Object.values(error.errors).flat().join(' ')
        : (error as Error).message;
}
