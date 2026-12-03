import { SettingLevel, SettingState } from '../core/models/setting.models';

/**
 * The questions, toasts and notes of the settings form (saving, resetting, a setting locked), as whole messages
 * marked for translation (agents/docs/development/translations.md).
 */

/** Two levels saved together, the second refused: `failed` is the level whose values need fixing. */
export function partlySaved(failed: SettingLevel): string {
    return failed === 'server'
        ? $localize`Settings of this space saved. Those of the whole server need fixing.`
        : $localize`Settings of the whole server saved. Those of this space need fixing.`;
}

/** What resetting a level asks first, and the toast once done; null for a level that can't be reset. */
export function resetTexts(level: SettingLevel): { question: string; done: string } | null {
    switch (level) {
        case 'server':
            return {
                question: $localize`Forget the saved settings and go back to the values in the server's \
configuration file? This cannot be undone.`,
                done: $localize`Settings reset to the server's configuration file.`,
            };
        case 'tenant':
            return {
                question: $localize`Forget this space's own settings and follow the server's again? \
This cannot be undone.`,
                done: $localize`This space follows the server's settings again.`,
            };
        case 'user':
            return {
                question: $localize`Forget your own settings and follow the space's again? This cannot be undone.`,
                done: $localize`Your settings follow the space's again.`,
            };
        default:
            return null;
    }
}

/** Why a setting in `state` cannot change at `level` (the level edited); `state` is not editable. */
export function lockedNote(state: SettingState, level: SettingLevel): string {
    switch (state.lockedBy) {
        case 'environment':
            return $localize`Set by the server's configuration: it can't be changed here.`;
        case 'server':
            return $localize`Locked by the server's settings.`;
        case 'tenant':
            return $localize`Locked by the space's settings.`;
    }
    if (state.scope === 'server' && level !== 'server')
        return $localize`A setting of the whole server: server administrators change it in the server's settings.`;
    if (level === 'server' && state.scope !== 'server') return $localize`Set in each space's own settings.`;
    return $localize`You don't have the right to change the settings of this section.`;
}

/**
 * The summary above the form after the server refused a save: `faulty` when some sections hold the errors, then the
 * messages `remaining` about no setting shown.
 */
export function refusedSummary(faulty: boolean, remaining: string[]): string {
    return (
        (faulty
            ? $localize`Some settings need fixing (see the marked sections).`
            : $localize`Could not save the settings.`) + (remaining.length ? ` ${remaining.join(' ')}` : '')
    );
}
