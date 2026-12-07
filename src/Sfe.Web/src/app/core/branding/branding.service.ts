import { computed, Injectable, Injector, inject, signal } from '@angular/core';
import { Api } from '../api/api.service';
import { readPreference, writePreference } from '../browser/preferences';
import { BrandingView } from './branding.models';

/** The last branding seen, so that the next page load shows the server's name and logo at once. */
const KEPT = 'sfe.branding';
/** The style sheet of the accent colour that index.html links (agents/docs/features/branding.md). */
const STYLE_SHEET = 'branding.css';
/** A picture's link as the server makes it: anything else is never used as an address. */
const PICTURE_LINK = /^api\/v1\/branding\/(?:logo|background)\?v=[0-9a-f-]+$/;

/**
 * How the server presents itself (agents/docs/features/branding.md): its name in place of "SFE" (top bars, sign-in
 * page, the tab's title through `BrandedTitle`), its logo in place of the folder, the sign-in page's picture. The
 * accent colour needs nothing here: index.html links its style sheet, so the first paint has it already.
 * Loaded once by the app at start; the administration's Branding page refreshes it after a change.
 */
@Injectable({ providedIn: 'root' })
export class Branding {
    private readonly injector = inject(Injector);
    private readonly view = signal<BrandingView | null>(keptView());
    private loading: Promise<void> | null = null;

    /** The server's name; null for SFE's own. */
    readonly name = computed(() => this.view()?.name ?? null);
    /** The name shown in the top bars and on the sign-in page. */
    readonly shownName = computed(() => this.name() ?? 'SFE');
    readonly logo = computed(() => pictureLink(this.view()?.logo));
    readonly background = computed(() => pictureLink(this.view()?.background));
    readonly accent = computed(() => this.view()?.accent ?? null);

    /** Asks the server once (later calls share the answer); SFE's own stays when it can't be reached. */
    load(): Promise<void> {
        return (this.loading ??= this.fetch());
    }

    /** Asks the server again, and the accent's style sheet with it: after the administration changed them. */
    async refresh(): Promise<void> {
        this.loading = null;
        await this.load();
        reloadStyleSheet();
    }

    /** Takes the branding a change answered. */
    show(view: BrandingView): void {
        this.keep(view);
    }

    private async fetch(): Promise<void> {
        try {
            this.keep(await this.injector.get(Api).branding());
        } catch {
            // Not reachable: what was seen last stays.
        }
    }

    private keep(view: BrandingView): void {
        this.view.set(view);
        writePreference(KEPT, JSON.stringify(view));
    }
}

/** The link of a picture when the server made it; null otherwise. */
export function pictureLink(link: string | null | undefined): string | null {
    return link && PICTURE_LINK.test(link) ? link : null;
}

function keptView(): BrandingView | null {
    try {
        const kept = JSON.parse(readPreference(KEPT, 'null')) as BrandingView | null;
        return kept && typeof kept === 'object' ? kept : null;
    } catch {
        return null;
    }
}

/**
 * Loads the accent's style sheet again, under a new address so that the browser asks: the new sheet replaces the old
 * one once loaded, so the colours never fall back to SFE's own meanwhile.
 */
function reloadStyleSheet(): void {
    const old = document.querySelector<HTMLLinkElement>(`link[href^="${STYLE_SHEET}"]`);
    if (!old) return;
    const next = old.cloneNode() as HTMLLinkElement;
    next.href = `${STYLE_SHEET}?v=${Date.now()}`;
    next.addEventListener('load', () => old.remove(), { once: true });
    next.addEventListener('error', () => next.remove(), { once: true });
    old.after(next);
}
