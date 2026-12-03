import { inject, Injectable } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';

/** The setting holding a layout: the space's default (its administrators') under each account's own. */
export const DASHBOARD_SETTING = 'browse.dashboard';

/**
 * Where Arrange saves the dashboard's layout: the account's preferences, or the space's settings. Each answers the
 * layout in effect afterwards (`api/config` loaded again, `dashboard`).
 */
@Injectable({ providedIn: 'root' })
export class DashboardLayoutSaves {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);

    /** `layout` as the account's own (right `account.preferences`). */
    async saveOwn(layout: string): Promise<string> {
        await this.api.savePreferenceChanges({ values: { [DASHBOARD_SETTING]: layout } });
        return this.reload();
    }

    /**
     * `layout` as the space's default (right `settings.interface`); with `alsoOwn`, the account's own layout is set to
     * the same value, which the server keeps as following the space: the administrator sees the default too.
     */
    async saveDefault(layout: string, alsoOwn: boolean): Promise<string> {
        await this.api.saveSettingChanges({ values: { [DASHBOARD_SETTING]: layout } }, 'tenant');
        if (alsoOwn) await this.api.savePreferenceChanges({ values: { [DASHBOARD_SETTING]: layout } });
        return this.reload();
    }

    /** Drops the account's own layout: the value inherited (the space's, else the app's own) is saved, as no value. */
    async forgetOwn(): Promise<string> {
        const view = await this.api.preferences();
        const inherited = view.keys?.[DASHBOARD_SETTING]?.inherited;
        const layout = typeof inherited === 'string' ? inherited : '';
        await this.api.savePreferenceChanges({ values: { [DASHBOARD_SETTING]: layout } });
        return this.reload();
    }

    private async reload(): Promise<string> {
        return (await this.config.load()).dashboard ?? '';
    }
}
