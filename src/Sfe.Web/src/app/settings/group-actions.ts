import { SettingLevel } from '../core/models/setting.models';
import { GroupAction } from './settings-schema';

/**
 * The action a group of settings shows at a level: a user's preferences only offer what concerns this browser (the
 * theme, the search history), so other actions give null there.
 */
export function actionAtLevel(level: SettingLevel, action: GroupAction | undefined): GroupAction | null | undefined {
    const forThisBrowser = action === 'browserTheme' || action === 'clearSearchHistory';
    return level === 'user' && !forThisBrowser ? null : action;
}
