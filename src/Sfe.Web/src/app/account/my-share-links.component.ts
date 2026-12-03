import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';

/** A link given to an external player, as `GET me/share-links` lists it. */
export interface ShareLinkInfo {
    id: number;
    tenantId: number;
    path: string;
    created: string;
    expires: string;
}

/** A page of links, newest first; `next` asks for the page after it. */
export interface ShareLinkPage {
    links: ShareLinkInfo[];
    next: number | null;
}

/**
 * My account › Share links (audit B9): the links the account gave to external players that still work, newest first,
 * each with Revoke (the player gets "no longer works" from then on). More pages on demand.
 */
@Component({
    selector: 'sfe-my-share-links',
    imports: [DatePipe],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <p class="settings-intro" i18n>
            Links you gave to external players (VLC, Infuse…) that still work. Revoke one you no longer want used: the
            player can't open the file with it any more. They also end by themselves when they expire.
        </p>
        @if (links().length === 0 && !loading()) {
            <p class="muted" i18n>No link works at the moment.</p>
        }
        <ul class="share-links">
            @for (link of links(); track link.id) {
                <li class="share-link">
                    <span class="share-link-path" translate="no">{{ link.path }}</span>
                    <span class="muted" i18n>until {{ link.expires | date: 'short' }}</span>
                    <button
                        type="button"
                        class="button"
                        title="Stop this link from working"
                        i18n-title
                        (click)="revoke(link)"
                        i18n
                    >Revoke</button>
                </li>
            }
        </ul>
        @if (next() !== null) {
            <button type="button" class="button" [disabled]="loading()" (click)="load()" i18n>Show more</button>
        }
    `,
})
export class MyShareLinksComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);
    protected readonly links = signal<ShareLinkInfo[]>([]);
    protected readonly next = signal<number | null>(null);
    protected readonly loading = signal(false);

    ngOnInit(): void {
        void this.load();
    }

    protected async load(): Promise<void> {
        this.loading.set(true);
        try {
            const page = await this.api.ownShareLinks(this.next());
            this.links.update((shown) => [...shown, ...page.links]);
            this.next.set(page.next);
        } catch (error) {
            this.toasts.error($localize`Could not load your links: ${(error as Error).message}:reason:`);
        } finally {
            this.loading.set(false);
        }
    }

    protected async revoke(link: ShareLinkInfo): Promise<void> {
        try {
            await this.api.revokeOwnShareLink(link.id);
            this.links.update((shown) => shown.filter((each) => each.id !== link.id));
            this.toasts.success($localize`The link no longer works.`);
        } catch (error) {
            this.toasts.error($localize`Could not revoke the link: ${(error as Error).message}:reason:`);
        }
    }
}
