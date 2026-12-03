import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ConfigService } from '../core/config.service';
import { SettingsForm } from '../settings/settings-form.service';

/**
 * The tabs of the administration page choosing whose settings show: this space's or the whole server's, each with a
 * dot while it has changes not saved yet. Placed on the tab list itself (`div[sfeSettingLevels]`), which keeps its
 * own attributes in the page's template.
 */
@Component({
    selector: 'div[sfeSettingLevels]',
    imports: [NgTemplateOutlet],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { '(keydown)': 'moveWithKeys($event)' },
    templateUrl: './setting-levels.component.html',
})
export class SettingLevelsComponent {
    protected readonly form = inject(SettingsForm);
    protected readonly config = inject(ConfigService);

    protected readonly spaceTitle = $localize`This space's own settings, used instead of the server's: they apply to \
this space only`;
    protected readonly serverTitle = $localize`The server's settings: the defaults of every space, and what the whole \
server shares`;

    /** Arrows, Home and End move to another level's tab, as in any tab list. */
    protected moveWithKeys(event: KeyboardEvent): void {
        const levels = this.form.levels();
        const index = levels.indexOf(this.form.level());
        const target = (
            { ArrowLeft: index - 1, ArrowRight: index + 1, Home: 0, End: levels.length - 1 } as Record<string, number>
        )[event.key];
        if (target === undefined) return;
        event.preventDefault();
        const level = levels[(target + levels.length) % levels.length];
        void this.form.useLevel(level);
        (event.currentTarget as HTMLElement).querySelector<HTMLElement>('#settings-level-' + level)?.focus();
    }
}
