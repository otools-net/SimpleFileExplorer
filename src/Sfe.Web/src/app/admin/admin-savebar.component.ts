import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { SettingLevel } from '../core/models/setting.models';
import { SettingsForm } from '../settings/settings-form.service';
import { checkedOf } from '../shared/events';
import { locateSettings } from './admin-sections';

/** The level tabs' names, in the save bar. */
const LEVEL_TITLES: Partial<Record<SettingLevel, string>> = {
    tenant: $localize`:settings level:This space`,
    server: $localize`:settings level:Whole server`,
};

/**
 * The save bar at the foot of the administration page: what is not saved yet, Show all settings, Reset to defaults,
 * Discard and Save. Placed on the footer itself (`footer[sfeAdminSavebar]`); saving is the page's, which then opens
 * the first sub-page with errors.
 */
@Component({
    selector: 'footer[sfeAdminSavebar]',
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './admin-savebar.component.html',
})
export class AdminSavebarComponent {
    protected readonly form = inject(SettingsForm);

    /** The settings tab of settings-schema.ts on screen, if any: its controls show then. */
    readonly settingsShown = input<string | undefined>();
    /** Save was asked for. */
    readonly save = output<void>();

    protected readonly checkedOf = checkedOf;

    protected readonly saveStatus = computed(() => {
        const changed = [...this.form.changedTabs()].map((id) => this.titleOfSettings(id)).filter(Boolean);
        const others = [...this.form.changedLevels()]
            .filter((level) => level !== this.form.level())
            .map((level) => LEVEL_TITLES[level]);
        if (changed.length)
            return others.length
                ? $localize`Not saved yet: ${changed.join(', ')}:pages:; also in ${others.join(', ')}:levels:`
                : $localize`Not saved yet: ${changed.join(', ')}:pages:`;
        if (others.length) return $localize`Not saved yet in ${others.join(', ')}:levels:`;
        // Servers without levels answer without states: their settings are the server's.
        if (this.form.states() && this.form.level() === 'tenant')
            return this.form.customized()
                ? $localize`This space has settings of its own`
                : $localize`Following the server's settings`;
        return this.form.customized() ? $localize`Using saved settings` : $localize`Using the server's configuration`;
    });
    protected readonly discardHint = computed(() =>
        this.form.levels().length > 1
            ? $localize`Undo the changes not saved yet, on every page of both tabs`
            : $localize`Undo the changes not saved yet, on every page`,
    );
    protected readonly resetHint = computed(() =>
        !this.form.customized()
            ? $localize`Nothing saved yet`
            : this.form.states() && this.form.level() === 'tenant'
              ? $localize`Forget the space's own settings and use the server's again (asks first)`
              : $localize`Forget the saved settings and go back to the server's configuration (asks first)`,
    );
    protected readonly saveHint = computed(() =>
        this.form.changedLevels().size > 1
            ? $localize`Save and apply the settings changed in both tabs: the whole server's, then this space's`
            : this.form.states() && this.form.level() === 'tenant'
              ? $localize`Save and apply the settings of every page, for everyone using this space`
              : $localize`Save and apply the settings of every page, for everyone using this server`,
    );

    /** "Section › Sub-page" of the tab `settings` of settings-schema.ts, the section alone when it has one sub-page. */
    private titleOfSettings(settings: string): string | undefined {
        const found = locateSettings(settings);
        return (
            found &&
            (found.section.subpages.length > 1
                ? `${found.section.title} › ${found.subpage.title}`
                : found.section.title)
        );
    }
}
