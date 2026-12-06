import type { SettingTab } from '../settings-schema';

/**
 * Public links of a space (agents/docs/features/public-shares.md, §7): whether its accounts may make them, and their
 * limits. A space's setting (`shares.*`, right `shares.manage`), with the server level for defaults and locks. Shown
 * as Spaces & accounts › Public link settings.
 */
export const SHARE_SETTINGS: SettingTab = {
    id: 'shares',
    title: $localize`Public links`,
    intro: $localize`A public link lets people who have no account see the files that an account chose, without \
signing in. To make one, people choose Share… in the menu of a file, a folder or a search.`,
    groups: [
        {
            title: $localize`Public links`,
            fields: [
                {
                    key: 'shares.enabled',
                    label: $localize`Let accounts make public links`,
                    type: 'checkbox',
                    hint: $localize`When this is on, the groups that have the right to share can make links that \
people without an account can open.`,
                    help: $localize`Anyone who has a link can open it without signing in, so it works for whoever \
receives it. If SFE is on the internet, use https only: over plain http, the links, their passwords and the files \
cross the network in clear. When you turn this off, every link of the space stops working. The links are kept, and \
they work again when this is back on, unless they have ended meanwhile.`,
                    onlyIn: 'external',
                },
                {
                    key: 'shares.maxDays',
                    label: $localize`Longest life of a link (days)`,
                    type: 'number',
                    min: 0,
                    max: 3650,
                    hint: $localize`A link must stop working within this many days. 0 lets a link work until its \
owner ends it.`,
                    help: $localize`SFE checks this limit when someone makes or changes a link. Links that were \
made before keep their end until someone changes them.`,
                    onlyIn: 'external',
                },
                {
                    key: 'shares.requirePassword',
                    label: $localize`Require a password on every link`,
                    type: 'checkbox',
                    hint: $localize`When this is on, nobody can make or change a link without giving it a \
password.`,
                    help: $localize`Links that were made before without a password keep working until someone \
changes them.`,
                    onlyIn: 'external',
                },
                {
                    key: 'shares.maxItems',
                    label: $localize`Most items in one link`,
                    type: 'number',
                    min: 1,
                    max: 1000,
                    hint: $localize`How many files and folders one link can give when someone shares a selection or \
the results of a search, from 1 to 1000.`,
                    onlyIn: 'external',
                },
                {
                    key: 'shares.maxDropMegabytes',
                    label: $localize`Most that a link can receive (MB)`,
                    type: 'number',
                    min: 0,
                    max: 1048576,
                    hint: $localize`The largest total that the owner of a link that receives files can choose for it. \
0 means that there is no maximum.`,
                    help: $localize`A link that receives files always has its own total, which its owner chooses \
when they make it. This setting limits that choice. SFE checks it when someone makes or changes a link, so links \
that were made before keep their total until someone changes them. The largest file that any upload can have is \
set in the Files settings.`,
                    onlyIn: 'external',
                },
            ],
        },
    ],
};
