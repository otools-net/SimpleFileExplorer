import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { Branding } from './branding.service';

/**
 * The server's logo and name in a top bar or on the sign-in page (inside `.brand`): SFE's folder and "SFE" until an
 * administrator gives others (agents/docs/features/branding.md).
 */
@Component({
    selector: 'sfe-brand-mark',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'brand-mark' },
    template: `@if (branding.logo(); as logo) {
            <img class="brand-logo" [src]="logo" alt="" />
        } @else {
            <svg sfeIcon="folder"></svg>
        }
        <span class="brand-name" translate="no">{{ branding.shownName() }}</span>`,
})
export class BrandMarkComponent {
    protected readonly branding = inject(Branding);
}
