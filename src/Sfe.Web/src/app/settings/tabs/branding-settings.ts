import type { SettingTab } from '../settings-schema';

/**
 * The Branding tab of the settings: the server's name and accent colour, server settings
 * (agents/docs/features/branding.md). The logo, the sign-in page's picture and the colour's preview are in the panel
 * under it (admin/branding/branding-setup.component.ts).
 */

export const BRANDING_SETTINGS: SettingTab = {
    id: 'branding',
    title: $localize`Branding`,
    intro: $localize`These settings change how SFE presents itself to everyone who opens it, on the sign-in page \
too. They are the whole server's settings.`,
    groups: [
        {
            title: $localize`Name and colour`,
            fields: [
                {
                    key: 'branding.name',
                    label: $localize`Server name`,
                    type: 'text',
                    placeholder: 'SFE',
                    hint: $localize`The name that the top bar, the sign-in page and the browser's tab show instead of \
SFE. Leave it empty to show SFE.`,
                    help: $localize`The name can have up to 40 characters, on one line. It is shown as plain text.`,
                },
                {
                    key: 'branding.accent',
                    label: $localize`Accent colour`,
                    type: 'text',
                    placeholder: '#2f6fe0',
                    hint: $localize`The colour of buttons, links and selected items, written as # and six digits. \
Leave it empty to use SFE's amber.`,
                    help: $localize`The colour must stand out from the background of both themes. When it doesn't, \
SFE uses a lighter shade of it on the dark theme, or a darker shade on the light theme. The preview below the \
settings shows the shade of each theme.`,
                },
            ],
        },
    ],
};
