import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { copyText } from '../core/copy-path.service';
import { ToastService } from '../core/feedback/toast.service';
import { qrCodeImage } from '../shared/qr/qr-code';
import { IconComponent } from '../shared/icon.component';

/** The size of the QR code drawn, in CSS pixels. */
const SIZE = 180;

/** A link's full address (`share#…` is relative to the app's address, as the server gives it). */
export function linkAddress(link: string): string {
    return new URL(link, document.baseURI).href;
}

/**
 * The address of a public link, ready to send: written out, Copy, and a QR code for a phone (drawn here, by
 * `qr-code.ts`). The address holds the link's secret: it is shown to its owner only.
 */
@Component({
    selector: 'sfe-share-link',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'share-link-ready' },
    templateUrl: './share-link.component.html',
})
export class ShareLinkComponent {
    private readonly toasts = inject(ToastService);

    /** The link as the server gives it (`share#…`). */
    readonly link = input.required<string>();

    protected readonly address = computed(() => linkAddress(this.link()));
    protected readonly image = signal<string | null>(null);
    protected readonly failed = signal(false);
    protected readonly size = SIZE;

    constructor() {
        effect(() => void this.draw(this.address()));
    }

    protected select(event: Event): void {
        (event.target as HTMLInputElement).select();
    }

    protected async copy(): Promise<void> {
        try {
            await copyText(this.address());
            this.toasts.show($localize`Link copied.`);
        } catch {
            this.toasts.error($localize`Could not copy the link. Select the address and copy it yourself.`);
        }
    }

    private async draw(address: string): Promise<void> {
        this.image.set(null);
        this.failed.set(false);
        try {
            const image = await qrCodeImage(address, SIZE);
            if (this.address() === address) this.image.set(image);
        } catch {
            this.failed.set(true);
        }
    }
}
