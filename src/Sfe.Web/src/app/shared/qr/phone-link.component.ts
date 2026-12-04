import { ChangeDetectionStrategy, Component, computed, effect, input, linkedSignal, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PhoneChoice } from './phone-addresses';
import { qrCodeImage } from './qr-code';

/** The size of the code drawn, in CSS pixels. */
const SIZE = 200;

/**
 * A QR code of an address a phone can open, with the address written under it and a list to pick another one when
 * there are several; or, when no phone can reach SFE at an address known here, the reason and what changes it.
 * Used by the administration overview's "Open on your phone" card and by the ⋮ menu's dialog.
 */
@Component({
    selector: 'sfe-phone-link',
    imports: [RouterLink],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'phone-link' },
    templateUrl: './phone-link.component.html',
})
export class PhoneLinkComponent {
    readonly choice = input.required<PhoneChoice>();
    /** The history state of the link to the Installation page (the administration page's). */
    readonly state = input<Record<string, unknown>>({});

    /** The address encoded: the first one until another is picked. */
    protected readonly address = linkedSignal(() => this.choice().addresses[0] ?? null);
    protected readonly image = signal<string | null>(null);
    protected readonly failed = signal(false);
    protected readonly size = SIZE;
    protected readonly installation = { section: 'system', page: 'installation' };
    protected readonly several = computed(() => this.choice().addresses.length > 1);

    constructor() {
        effect(() => void this.draw(this.address()));
    }

    protected pick(event: Event): void {
        this.address.set((event.target as HTMLSelectElement).value);
    }

    private async draw(address: string | null): Promise<void> {
        this.image.set(null);
        this.failed.set(false);
        if (!address) return;
        try {
            const image = await qrCodeImage(address, SIZE);
            if (this.address() === address) this.image.set(image);
        } catch {
            this.failed.set(true);
        }
    }
}
