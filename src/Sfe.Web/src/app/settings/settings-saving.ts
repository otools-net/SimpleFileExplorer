import { inject, signal } from '@angular/core';
import { Api, ApiError } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { SettingLevel, SettingState, SettingsView } from '../core/models/setting.models';
import { ThemeService } from '../core/browser/theme.service';
import { ToastService } from '../core/feedback/toast.service';
import { SidebarService } from '../library/sidebar/sidebar.service';
import type { SaveOutcome } from './settings-form.service';
import { LevelEdits } from './level-edits';
import { SettingField } from './settings-schema';
import { partlySaved, resetTexts } from './settings-texts';
import { changesOf, invalidNumbers } from './setting-values';

/**
 * The levels in the order they save: a level above first, so that one below is checked against what it then inherits.
 */
const SAVE_ORDER: SettingLevel[] = ['server', 'tenant', 'user'];

/** What `SettingsSaving` reads of the form, and asks it to do (`SettingsForm`). */
export interface SavingHost {
    readonly fields: ReadonlyMap<string, SettingField>;
    level(): SettingLevel;
    states(): Record<string, SettingState> | null;
    /** Fills the form with the settings of the level shown, as the server answered. */
    fill(view: SettingsView): void;
    /** Shows `level` (its kept changes over its settings) unless it shows already. */
    showLevel(level: SettingLevel): Promise<void>;
    showErrors(errors: Record<string, string[]> | null): void;
    /** Forgets the changes kept for `level`, now saved. */
    forget(level: SettingLevel): void;
}

/**
 * Saving the settings form (every level changed, in order) and resetting a level, then reloading what the client
 * derives from the settings. Made by `SettingsForm`, in its injection context.
 */
export class SettingsSaving {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);
    private readonly sidebar = inject(SidebarService);
    private readonly config = inject(ConfigService);
    private readonly theme = inject(ThemeService);

    readonly saving = signal(false);

    constructor(private readonly host: SavingHost) {}

    /**
     * Saves the changes of every level (`all`), the server's before the space's, sending only the settings changed. A
     * level whose values are refused shows (with its errors) and keeps its changes; the levels saved before it stay
     * saved.
     */
    async save(all: ReadonlyMap<SettingLevel, LevelEdits>): Promise<SaveOutcome> {
        const shown = this.host.level();
        const levels = SAVE_ORDER.filter((level) => all.has(level));
        if (await this.refuseInvalidNumbers(levels, all)) return 'invalid';

        const saved: SettingLevel[] = [];
        this.saving.set(true);
        try {
            for (const level of levels) {
                const edits = all.get(level);
                const stopped = edits && (await this.saveLevel(level, edits, saved));
                if (stopped) return stopped;
            }
        } finally {
            this.saving.set(false);
        }
        this.toasts.success(shown === 'user' ? $localize`Your settings saved.` : $localize`Settings saved.`);
        if (saved.length) await this.applied();
        return 'saved';
    }

    /** Forgets the saved settings of the level shown (after asking); true when done. */
    async reset(): Promise<boolean> {
        const level = this.host.level();
        const texts = resetTexts(level);
        if (!texts || !confirm(texts.question)) return false;
        try {
            this.host.fill(
                await (level === 'user'
                    ? this.api.resetPreferences()
                    : this.api.resetSettings(this.host.states() ? level : undefined)),
            );
            this.toasts.show(texts.done);
            await this.applied();
            return true;
        } catch (error) {
            this.toasts.error($localize`Could not reset the settings: ${(error as Error).message}:reason:`);
            return false;
        }
    }

    /**
     * Checks the numbers first, in the order the levels save (`levels`, each one `all` has): the first level with a
     * wrong one shows; true then.
     */
    private async refuseInvalidNumbers(
        levels: SettingLevel[],
        all: ReadonlyMap<SettingLevel, LevelEdits>,
    ): Promise<boolean> {
        for (const level of levels) {
            const edits = all.get(level);
            const local = edits && invalidNumbers(edits.controls, this.host.fields);
            if (local) {
                await this.host.showLevel(level);
                this.host.showErrors(local);
                return true;
            }
        }
        return false;
    }

    /**
     * Saves the changes of one level, added to `saved` once done; the outcome when it stopped the save (refused or
     * failed), else null. The level shown takes the server's answer; another one forgets its kept changes.
     */
    private async saveLevel(
        level: SettingLevel,
        edits: LevelEdits,
        saved: SettingLevel[],
    ): Promise<SaveOutcome | null> {
        const changes = changesOf(edits, level, this.host.fields);
        try {
            const view =
                level === 'user'
                    ? await this.api.savePreferenceChanges(changes)
                    : await this.api.saveSettingChanges(changes, this.host.states() ? level : undefined);
            saved.push(level);
            if (level === this.host.level()) this.host.fill(view);
            else this.host.forget(level);
            return null;
        } catch (error) {
            return this.notSaved(level, error, saved.length > 0);
        }
    }

    /**
     * A level's save went wrong: refused values show by their fields (`invalid`), anything else is a toast
     * (`failed`). The levels saved before it apply first.
     */
    private async notSaved(level: SettingLevel, error: unknown, someSaved: boolean): Promise<SaveOutcome> {
        if (someSaved) await this.applied();
        if (error instanceof ApiError && error.errors) {
            await this.host.showLevel(level);
            this.host.showErrors(error.errors);
            if (someSaved) this.toasts.warning(partlySaved(level));
            return 'invalid';
        }
        this.toasts.error($localize`Could not save the settings: ${(error as Error).message}:reason:`);
        return 'failed';
    }

    /** The settings changed on the server: reload what the client derives from them (theme, links, page sizes...). */
    private async applied(): Promise<void> {
        this.sidebar.refresh();
        try {
            this.theme.setDefault((await this.config.load()).theme);
        } catch (error) {
            this.toasts.error($localize`Could not reload the settings: ${(error as Error).message}:reason:`);
        }
    }
}
