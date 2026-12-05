import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { searchAdmin, resultParams } from '../../admin/admin-search';
import { visibleSections } from '../../admin/admin-sections';
import { ConfigService } from '../../core/config.service';
import { ItemMenu } from '../../files/commands/item-menu';
import { FolderMenu } from '../../library/folder-menu';
import { ListingStore } from '../../library/listing.store';
import { ContextMenu } from '../../menus/context-menu';
import { canOpenWizard, WIZARDS } from '../../wizards/wizard-registry';
import { menuActions, PALETTE_LIMITS, PaletteItem } from './palette-item';

/**
 * The actions of the palette, from the action registry (`ItemCommands`, through the menus that show it): on the
 * listing, those of the selection, else of the folder or the search listed; on another page, the page's menu. And the
 * administration's sections, sub-pages and wizards that the session may open (`searchAdmin`).
 */
@Injectable()
export class PaletteActions {
    private readonly store = inject(ListingStore);
    private readonly itemMenu = inject(ItemMenu);
    private readonly folderMenu = inject(FolderMenu);
    private readonly contextMenu = inject(ContextMenu);
    private readonly config = inject(ConfigService);
    private readonly router = inject(Router);

    /** The actions allowed now: what the menus show, without the greyed entries. */
    actions(): PaletteItem[] {
        if (!document.querySelector('sfe-library-page')) return menuActions(this.contextMenu.page()?.entries() ?? []);
        const selected = this.store.selectedItems();
        return selected.length
            ? menuActions(this.itemMenu.entries(selected[0]))
            : menuActions(this.folderMenu.entries());
    }

    /** The pages of the administration (not single settings) whose words hold `query`. */
    admin(query: string): PaletteItem[] {
        const sections = visibleSections((rights) => this.config.canAny(rights));
        const mode = this.config.config()?.mode;
        const wizards = WIZARDS.filter((wizard) => canOpenWizard(wizard, (right) => this.config.can(right), mode));
        return searchAdmin(query, sections, wizards)
            .filter((result) => !result.setting)
            .slice(0, PALETTE_LIMITS.admin)
            .map((result) => ({
                kind: 'admin',
                label: result.title,
                detail: result.where,
                icon: result.wizard ? 'plus' : 'settings',
                run: () =>
                    void this.router.navigate([result.wizard ? '/wizard' : '/admin'], {
                        queryParams: resultParams(result),
                    }),
            }));
    }
}
