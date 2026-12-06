import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { ChangeFeed } from '../change-feed.service';
import { MainMenuListComponent } from './main-menu-list.component';
import { Popovers } from './popovers.service';

/**
 * The ⋮ menu: its button, and its entries (`MainMenuListComponent`) in a `@defer` block fetched right after the first
 * render, which keeps them and the administration's sections they read out of the first download
 * (agents/docs/development/bundle-size.md). While keep alive pings the library folder, a dot on the button says how it
 * goes: green, or a yellow ! when the folder doesn't answer (and a line in the menu). The yellow ! also shows, for
 * everyone, while the server doesn't answer (`ChangeFeed.serverLost`), with its own line.
 */
@Component({
    selector: 'sfe-main-menu',
    imports: [IconComponent, MainMenuListComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'menu' },
    template: `
        <button
            type="button"
            class="icon-button"
            aria-haspopup="menu"
            [title]="buttonTitle()"
            aria-controls="menu"
            [attr.aria-label]="buttonLabel()"
            [attr.aria-expanded]="isOpen()"
            (click)="popovers.toggle('menu')"
        >
            <svg sfeIcon="more"></svg>
            @if (serverLost() || keepAlive() !== 'none') {
                <span class="menu-keep-alive" [class.failing]="warning()" aria-hidden="true">{{
                    warning() ? '!' : ''
                }}</span>
            }
        </button>
        @defer (on immediate) {
            <div sfeMainMenuList class="popover menu-list" id="menu" role="menu" [hidden]="!isOpen()"></div>
        }
    `,
})
export class MainMenuComponent {
    protected readonly popovers = inject(Popovers);
    private readonly feed = inject(ChangeFeed);

    /** How keep alive goes (the change feed): a dot on the button; nothing when it is off. */
    protected readonly keepAlive = this.feed.keepAlive;
    /** The server doesn't answer (the change feed is lost): the yellow !, for everyone. */
    protected readonly serverLost = this.feed.serverLost;

    protected readonly isOpen = computed(() => this.popovers.open() === 'menu');
    protected readonly warning = computed(() => this.serverLost() || this.keepAlive() === 'failing');
    protected readonly buttonTitle = computed(() => {
        if (this.serverLost())
            return $localize`Scanning, administration, your account and more. The server isn't answering.`;
        if (this.keepAlive() === 'failing')
            return $localize`Scanning, administration, your account and more. The network folder isn't answering.`;
        if (this.keepAlive() === 'ok')
            return $localize`Scanning, administration, your account and more. The network folder is answering.`;
        return $localize`Scanning, administration, your account and more.`;
    });
    protected readonly buttonLabel = computed(() =>
        this.serverLost()
            ? $localize`More (server not answering)`
            : this.keepAlive() === 'failing'
              ? $localize`More (network folder not answering)`
              : $localize`More`,
    );
}
