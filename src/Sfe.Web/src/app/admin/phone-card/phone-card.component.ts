import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { adminChoice, isLoopbackHost, NetworkAddresses } from '../../shared/qr/phone-addresses';
import { PhoneLinkComponent } from '../../shared/qr/phone-link.component';

/**
 * "Open on your phone" on the administration overview: a QR code of the address the administrator opened SFE at,
 * or, when that is `localhost`, of the server's addresses on the local network (`api/system/addresses`, server
 * administrators only: nobody else learns them). A Local server, or one listening on this computer only, gets the
 * reason instead.
 */
@Component({
    selector: 'sfe-phone-card',
    imports: [PhoneLinkComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        @if (choice(); as choice) {
            <section class="phone-card" aria-labelledby="phone-card-title">
                <h3 id="phone-card-title" i18n>Open on your phone</h3>
                <sfe-phone-link [choice]="choice" [state]="state()" />
            </section>
        }
    `,
})
export class PhoneCardComponent {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);

    /** The history state the administration page's links carry. */
    readonly state = input<Record<string, unknown>>({});

    private readonly base = new URL(document.baseURI);
    /** The server's addresses; null until read, or when not asked (an address that isn't loopback, no right). */
    private readonly server = signal<NetworkAddresses | null>(null);
    private readonly waiting = signal(false);

    protected readonly choice = computed(() => {
        const mode = this.config.config()?.mode;
        return this.waiting() ? null : adminChoice(this.base, mode, this.server());
    });

    constructor() {
        const mode = this.config.config()?.mode;
        if (mode === 'local' || !isLoopbackHost(this.base.hostname) || !this.config.can('server.settings')) return;
        this.waiting.set(true);
        this.api
            .networkAddresses()
            .then(
                (found) => this.server.set(found),
                () => undefined,
            )
            .finally(() => this.waiting.set(false));
    }
}
