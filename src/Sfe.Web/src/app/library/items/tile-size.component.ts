import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { TILE_SIZES, TileSize } from './tile-size';

/**
 * The slider setting the size of the tiles of the grid views (`TileSize`): in the top bar on wide screens, in the ⋮
 * menu on phones (`top-bar/tile-size.css`).
 */
@Component({
    selector: 'sfe-tile-size',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'tile-size' },
    template: `
        <label title="Make the tiles smaller or larger. This browser keeps the size." i18n-title>
            <svg sfeIcon="zoom-out"></svg>
            <input
                type="range"
                aria-label="Tile size"
                i18n-aria-label
                [min]="sizes.min"
                [max]="sizes.max"
                [step]="sizes.step"
                [value]="tiles.size()"
                [attr.aria-valuetext]="valueText()"
                (input)="tiles.set(+$any($event.target).value)"
            >
            <svg sfeIcon="zoom-in"></svg>
        </label>
    `,
})
export class TileSizeComponent {
    protected readonly tiles = inject(TileSize);
    protected readonly sizes = TILE_SIZES;

    protected valueText(): string {
        return $localize`${this.tiles.size()}:percent: percent of the usual size`;
    }
}
