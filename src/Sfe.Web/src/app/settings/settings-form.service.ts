import { computed, inject, Injectable, signal } from '@angular/core';
import { Api } from '../core/api.service';
import { ConfigService } from '../core/config.service';
import { SettingLevel, SettingState, SettingsView } from '../core/setting.models';
import { readPreference, writePreference } from '../core/preferences';
import { Rights, SETTINGS_RIGHTS } from '../core/rights';
import { onlyInModeNote } from '../core/server-modes';
import { SettingField, SettingGroup, SIMPLE_SETTINGS, TABS } from './settings-schema';
import { lockedNote, refusedSummary } from './settings-texts';
import { controlsOf, lockedKeys } from './setting-values';
import { editsOf, LevelEdits, withoutLevel } from './level-edits';
import { fieldsByKey, presetsByFill, tabsByKey } from './settings-keys';
import { SettingsSaving } from './settings-saving';
import { SettingsHistories } from './settings-histories';

const SHOW_ALL_KEY = 'sfe.settings.showAll';
const LEVEL_KEY = 'sfe.settings.level';

export type ControlValue = string | boolean;

/** What a save came to: `invalid` = errors are shown by their fields. */
export type SaveOutcome = 'saved' | 'invalid' | 'failed';

export const settingFieldId = (key: string) => `setting-${key.replaceAll('.', '-')}`;
export const isSimpleGroup = (group: SettingGroup) => group.fields.some((field) => SIMPLE_SETTINGS.has(field.key));

/**
 * The server settings being edited on the administration page. Each tab of settings-schema.ts shows in its own
 * sub-page, but they are one form: changes are kept while moving between pages and saved together, and the errors
 * coming back mark the tabs (`faultyTabs`) holding them. Only the most used settings show until `showAll`.
 *
 * The levels (this space, the whole server) are edited one at a time, but each keeps its changes while another is
 * shown (`pending`), and Save saves every level changed. Only the settings changed are sent: a level's other values,
 * loaded before another level changed, never pin what it inherits. `SettingsSaving` saves and resets,
 * `SettingsHistories` clears the history lists.
 */
@Injectable()
export class SettingsForm {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);

    private readonly fields = fieldsByKey(TABS);
    /** Field or group key → tab id. */
    private readonly tabOfKey = tabsByKey(TABS);
    /** Field filled by a `preset` choice → that choice. */
    private readonly presetOfFill = presetsByFill(this.fields);
    /** The `preset` choices set to "Custom…" (picked, or a filled field edited) since the form was filled. */
    private readonly customPresets = signal<ReadonlySet<string>>(new Set());

    /** The controls as loaded: what "unsaved" compares with. */
    private readonly saved = signal<Record<string, ControlValue>>({});
    /** The controls' values by field key: text, or a boolean for check boxes. */
    private readonly controls = signal<Record<string, ControlValue>>({});

    readonly loaded = signal(false);
    readonly loadError = signal<string | null>(null);
    /** Messages by field or group key. */
    readonly errors = signal<Record<string, string>>({});
    readonly summary = signal<string | null>(null);
    readonly customized = signal(false);
    private readonly saver = new SettingsSaving({
        fields: this.fields,
        level: () => this.level(),
        states: () => this.states(),
        fill: (view) => this.fill(view),
        showLevel: (level) => this.showLevel(level),
        showErrors: (errors) => this.showErrors(errors),
        forget: (level) => this.pending.update((pending) => withoutLevel(pending, level)),
    });
    private readonly histories = new SettingsHistories();
    readonly saving = this.saver.saving;
    readonly showAll = signal(readPreference(SHOW_ALL_KEY, '0') === '1');

    /**
     * The level edited: the space's settings (`tenant`), the server's, which are the defaults of every space
     * (`server`), or the signed-in user's own preferences (`user`, see `forUser`).
     */
    readonly level = signal<SettingLevel>('tenant');
    /**
     * How each setting shows at that level: where its value comes from, whether it can change or be locked; null from
     * servers without levels.
     */
    readonly states = signal<Record<string, SettingState> | null>(null);
    /** The settings locked at this level, as loaded and as ticked. */
    private readonly savedLocks = signal<ReadonlySet<string>>(new Set());
    private readonly locks = signal<ReadonlySet<string>>(new Set());
    /** The level was picked (or fixed by `forUser`): loading again keeps it. */
    private levelChosen = false;
    /** The changes not saved of the levels not shown (or still loading), put back when they show again. */
    private readonly pending = signal<ReadonlyMap<SettingLevel, LevelEdits>>(new Map());

    /**
     * The levels of the administration page the session may edit: the space's, and the server's for server
     * administrators.
     */
    readonly levels = computed<SettingLevel[]>(() => {
        const rights = this.config.rights();
        return [
            ...(Object.values(SETTINGS_RIGHTS).some((right) => rights.has(right)) ? ['tenant' as const] : []),
            ...(rights.has(Rights.serverSettings) ? ['server' as const] : []),
        ];
    });

    readonly faultyTabs = computed(
        () =>
            new Set(
                Object.keys(this.errors())
                    .map((key) => this.tabOfKey.get(key))
                    .filter(Boolean),
            ),
    );
    /** The changes not saved of the level shown; null when there are none. */
    private readonly edits = computed<LevelEdits | null>(() =>
        editsOf({
            saved: this.saved(),
            controls: this.controls(),
            savedLocks: this.savedLocks(),
            locks: this.locks(),
            customPresets: this.customPresets(),
        }),
    );
    /** The tabs of the level shown with changes not saved yet (values or locks). */
    readonly changedTabs = computed(() => {
        const edits = this.edits();
        return new Set(
            edits
                ? [...Object.keys(edits.controls), ...edits.locked, ...edits.unlocked].map((key) =>
                      this.tabOfKey.get(key)!,
                  )
                : [],
        );
    });
    /** The levels with changes not saved yet: the one shown, and those kept while another shows. */
    readonly changedLevels = computed(
        () => new Set([...this.pending().keys(), ...(this.edits() ? [this.level()] : [])]),
    );
    /** Some level has changes not saved yet: Save saves them all, Discard forgets them all. */
    readonly changed = computed(() => this.changedLevels().size > 0);

    /**
     * Edits the user's own preferences (the user level) rather than the space's or server's settings: only the
     * settings each user may set for themselves show.
     */
    forUser(): this {
        this.level.set('user');
        this.levelChosen = true;
        return this;
    }

    async load(): Promise<void> {
        if (!this.levelChosen) {
            // The level picked last time in this browser, when the session may still edit it.
            const remembered = readPreference(LEVEL_KEY) as SettingLevel | null;
            const levels = this.levels();
            this.level.set(remembered && levels.includes(remembered) ? remembered : (levels[0] ?? 'tenant'));
            this.levelChosen = true;
        }
        const level = this.level();
        try {
            const view = await (level === 'user' ? this.api.preferences() : this.api.settings(level));
            // Another level was picked meanwhile: its own load fills the form.
            if (level !== this.level()) return;
            this.fill(view);
            this.restore(level);
            this.loadError.set(null);
        } catch (error) {
            if (level === this.level()) this.loadError.set((error as Error).message);
        }
    }

    /**
     * Edits another level; remembered by the browser. The changes not saved of the level left are kept, and come
     * back over its settings (loaded again, so what it inherits is current) when it shows again.
     */
    async useLevel(level: SettingLevel): Promise<void> {
        if (level === this.level()) return;
        this.keep();
        writePreference(LEVEL_KEY, level);
        this.level.set(level);
        this.loaded.set(false);
        await this.load();
    }

    /** Keeps the changes of the level shown in `pending` (none: forgets what it had there). */
    private keep(): void {
        // Not loaded yet: its changes, if any, are still in `pending`.
        if (!this.loaded()) return;
        const edits = this.edits();
        const level = this.level();
        this.pending.update((pending) => {
            const next = new Map(pending);
            if (edits) next.set(level, edits);
            else next.delete(level);
            return next;
        });
    }

    /**
     * Puts the kept changes of `level` back over its settings, just loaded. A setting this level can no longer change
     * (locked above, or no longer in the person's sections) drops its change, as does a lock it can no longer set.
     */
    private restore(level: SettingLevel): void {
        const edits = this.pending().get(level);
        if (!edits) return;
        this.pending.update((pending) => withoutLevel(pending, level));
        const editable = (key: string) => this.state(key)?.editable !== false;
        const lockable = (key: string) => Boolean(this.state(key)?.lockable);
        this.controls.update((controls) => ({
            ...controls,
            ...Object.fromEntries(Object.entries(edits.controls).filter(([key]) => key in controls && editable(key))),
        }));
        this.locks.update((locks) => {
            const next = new Set(locks);
            edits.locked.forEach((key) => lockable(key) && next.add(key));
            edits.unlocked.forEach((key) => lockable(key) && next.delete(key));
            return next;
        });
        this.customPresets.set(edits.customPresets);
    }

    /** The state of a setting at this level; undefined from servers without levels. */
    state(key: string): SettingState | undefined {
        return this.states()?.[key];
    }

    /** A setting this level cannot change: shown, disabled, with why (`lockNote`). */
    fieldLocked(field: SettingField): boolean {
        if (this.otherMode(field)) return true;
        const state = this.state(field.type === 'preset' ? field.fills.url : field.key);
        return state !== undefined && !state.editable;
    }

    /** A setting only the other mode uses (`onlyIn`): the server ignores it in this one. */
    private otherMode(field: SettingField): boolean {
        const mode = this.config.config()?.mode;
        return !!field.onlyIn && !!mode && mode !== field.onlyIn;
    }

    /** Why a setting cannot change at this level; null when it can. */
    lockNote(field: SettingField): string | null {
        if (this.otherMode(field)) return onlyInModeNote(field.onlyIn!);
        const state = this.state(field.type === 'preset' ? field.fills.url : field.key);
        return !state || state.editable ? null : lockedNote(state, this.level());
    }

    /** This level can lock the setting for the levels below (libraries, users). */
    lockable(field: SettingField): boolean {
        return field.type !== 'preset' && Boolean(this.state(field.key)?.lockable);
    }

    locked(key: string): boolean {
        return this.locks().has(key);
    }

    setLocked(key: string, locked: boolean): void {
        this.locks.update((locks) => {
            const next = new Set(locks);
            if (locked) next.add(key);
            else next.delete(key);
            return next;
        });
    }

    control(key: string): ControlValue {
        return this.controls()[key] ?? '';
    }

    setControl(key: string, value: ControlValue): void {
        this.controls.update((controls) => ({ ...controls, [key]: value }));
        // Editing a filled field by hand makes its choice "Custom…", which stays even if the link is emptied.
        const preset = this.presetOfFill.get(key);
        if (preset) this.customPresets.update((keys) => new Set(keys).add(preset.key));
    }

    fieldHidden(field: SettingField): boolean {
        // A user's preferences: only the settings users set for themselves, all of them.
        if (this.level() === 'user')
            return this.state(field.type === 'preset' ? field.fills.url : field.key)?.scope !== 'user';
        return !this.showAll() && !SIMPLE_SETTINGS.has(field.key);
    }

    groupHidden(group: SettingGroup): boolean {
        if (this.level() === 'user') return group.fields.every((field) => this.fieldHidden(field));
        return !this.showAll() && !isSimpleGroup(group);
    }

    setShowAll(all: boolean): void {
        writePreference(SHOW_ALL_KEY, all ? '1' : '0');
        this.showAll.set(all);
    }

    /**
     * The entry of a `preset` choice matching its link field, "custom" when none does, '' without a link, unless
     * "Custom…" was picked (or the fields edited) since: an empty link is then being written.
     */
    presetValue(field: SettingField): string {
        if (field.type !== 'preset') return '';
        const url = String(this.control(field.fills.url)).trim();
        const index = field.presets.findIndex((preset) => preset[2] === url);
        return !url ? (this.customPresets().has(field.key) ? 'custom' : '') : index >= 0 ? String(index) : 'custom';
    }

    /** The fields a `preset` choice fills are disabled while it is "None": there is nothing to write in them. */
    fieldDisabled(field: SettingField): boolean {
        const preset = this.presetOfFill.get(field.key);
        return Boolean(preset) && this.presetValue(preset!) === '';
    }

    /**
     * Fills the fields of a `preset` choice. "Custom…" fills nothing: it enables the fields, brings the link field
     * into view (the full view, if needed) and returns its key, to be written by hand.
     */
    applyPreset(field: SettingField, value: string): string | null {
        if (field.type !== 'preset') return null;
        if (value === 'custom') {
            this.customPresets.update((keys) => new Set(keys).add(field.key));
            if (!SIMPLE_SETTINGS.has(field.fills.url)) this.showAll.set(true);
            return field.fills.url;
        }
        const preset = field.presets[Number(value)];
        this.setControl(field.fills.url, value && preset ? preset[2] : '');
        this.setControl(field.fills.name, value && preset ? preset[1] : '');
        this.customPresets.update((keys) => {
            const next = new Set(keys);
            next.delete(field.key);
            return next;
        });
        return null;
    }

    /** Back to the values last loaded or saved, at every level. */
    discard(): void {
        this.pending.set(new Map());
        this.controls.set(this.saved());
        this.locks.set(this.savedLocks());
        this.customPresets.set(new Set());
        this.showErrors(null);
    }

    /**
     * Saves the changes of every level, the server's before the space's, sending only the settings changed. A level
     * whose values are refused shows (with its errors) and keeps its changes; the levels saved before it stay saved.
     */
    save(): Promise<SaveOutcome> {
        const all = new Map(this.pending());
        const own = this.edits();
        if (own) all.set(this.level(), own);
        return this.saver.save(all);
    }

    /** Shows `level` (its kept changes over its settings) unless it shows already. */
    private async showLevel(level: SettingLevel): Promise<void> {
        if (level !== this.level()) await this.useLevel(level);
    }

    /** Forgets the saved settings (after asking); true when done. */
    reset(): Promise<boolean> {
        return this.saver.reset();
    }

    clearHistory(): Promise<void> {
        return this.histories.clearTagHistory(this.control('tags.sidebarSearched') === true);
    }

    /** Kept by the browser, so nothing is asked of the server. */
    clearSearchHistory(): void {
        this.histories.clearSearchHistory();
    }

    private fill(settings: SettingsView): void {
        const controls = controlsOf(settings, this.fields);
        this.saved.set(controls);
        this.controls.set(controls);
        const states = settings.keys ?? null;
        const locks = lockedKeys(states);
        this.states.set(states);
        this.savedLocks.set(locks);
        this.locks.set(locks);
        this.customPresets.set(new Set());
        this.customized.set(settings.customized);
        this.loaded.set(true);
        this.showErrors(null);
    }

    /** Shows `errors` (messages by setting key) next to their fields; messages for unknown keys go to the summary. */
    private showErrors(errors: Record<string, string[]> | null): void {
        const known: Record<string, string> = {};
        const remaining: string[] = [];
        for (const [key, messages] of Object.entries(errors ?? {})) {
            if (this.tabOfKey.has(key)) known[key] = messages.join(' ');
            else remaining.push(...messages);
        }
        // An error about a setting the simple view hides needs it shown to be fixed.
        if (!this.showAll() && Object.keys(known).some((key) => !SIMPLE_SETTINGS.has(key))) this.showAll.set(true);
        this.errors.set(known);
        this.summary.set(errors ? refusedSummary(this.faultyTabs().size > 0, remaining) : null);
    }
}
