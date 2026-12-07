import { DOCUMENT, effect, inject, Injectable, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Branding } from './branding.service';

/** How every page's title ends (`Sign in – SFE`, `Holidays – SFE`). */
const SUFFIX = ' – SFE';

/**
 * The tab's title with the server's name in place of SFE (agents/docs/features/branding.md): pages keep setting
 * `… – SFE` through `Title`, provided as this class (app.config.ts). The title is written again when the name arrives.
 */
@Injectable()
export class BrandedTitle extends Title {
    private readonly branding = inject(Branding);
    private asked = '';

    constructor() {
        super(inject(DOCUMENT));
        effect(() => {
            const name = this.branding.name();
            untracked(() => {
                if (this.asked) super.setTitle(brandedTitle(this.asked, name));
            });
        });
    }

    override setTitle(title: string): void {
        this.asked = title;
        super.setTitle(brandedTitle(title, this.branding.name()));
    }
}

/** `title` ending with the server's name instead of SFE, when it has one. */
export function brandedTitle(title: string, name: string | null): string {
    return name && title.endsWith(SUFFIX) ? `${title.slice(0, -SUFFIX.length)} – ${name}` : title;
}
