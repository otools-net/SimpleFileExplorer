import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ListingStore } from '../listing.store';
import { IconComponent } from '../../shared/icon.component';
import { TILE_SIZES, TileSize } from './tile-size';

/**
 * The slider setting the size of the tiles of the grid views (`TileSize`), and in the grid the button switching
 * between justified rows and square tiles: in the top bar on wide screens, in the ⋮ menu on phones
 * (`top-bar/tile-size.css`).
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
        @if (squares() !== null) {
            <button
                type="button"
                class="icon-button ghost"
                aria-label="Square tiles"
                i18n-aria-label
                [attr.aria-pressed]="squares()"
                [title]="squares() ? justifiedTitle : squaresTitle"
                (click)="tiles.setShape(squares() ? 'justified' : 'squares')"
            >
                <svg sfeIcon="crop"></svg>
            </button>
        }
    `,
})
export class TileSizeComponent {
    protected readonly tiles = inject(TileSize);
    private readonly store = inject(ListingStore);
    protected readonly sizes = TILE_SIZES;
    /** Whether the grid shows squares; null in the timeline, whose cells are always square. */
    protected readonly squares = computed(() =>
        this.store.view() === 'grid' ? this.tiles.shape() === 'squares' : null,
    );
    protected readonly squaresTitle = $localize`Show every tile as a square. The pictures are cropped to fill them.`;
    protected readonly justifiedTitle = $localize`Show each picture whole, in rows of the same height.`;

    protected valueText(): string {
        return $localize`${this.tiles.size()}:percent: percent of the usual size`;
    }
}
