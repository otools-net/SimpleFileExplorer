import { Rights } from '../core/rights';
import { ALL_TOKENS_PAGE, TOKEN_SETTINGS_PAGE } from '../tokens/token-pages';
import { SYNC_JOBS_PAGE } from '../sync/sync-page';
import { WEBHOOKS_PAGE } from '../webhooks/webhook-page';
import { AdminSection, page, settingsPage } from './admin-section.models';

/** The sections of the groups Access (spaces and accounts) and Server. */
export const ACCESS_SERVER_SECTIONS: AdminSection[] = [
    {
        id: 'access',
        group: 'access',
        title: $localize`Spaces & accounts`,
        icon: 'group',
        description: $localize`Who can sign in, which spaces they see, and what they may do in each. A space is one \
library with its own groups and accounts.`,
        subpages: [
            page(
                'spaces',
                $localize`Spaces`,
                $localize`Each space's library, and the way to its groups, accounts, folder rules and visitors.`,
                Rights.manageTenants,
                Rights.manageMembers,
            ),
            page(
                'accounts',
                $localize`Accounts`,
                $localize`Everyone who can sign in, with the spaces each one sees and their groups there.`,
                Rights.manageUsers,
                Rights.manageMembers,
            ),
            page(
                'groups',
                $localize`Groups`,
                $localize`The groups of a space, each a set of rights: what its members may do there.`,
                Rights.manageMembers,
            ),
            page(
                'folders',
                $localize`Folder access`,
                $localize`What a group or one account may do in a folder: hidden, read only, or read and write.`,
                Rights.manageMembers,
            ),
            page(
                'visitors',
                $localize`Visitors`,
                $localize`Whether people without an account may browse a space, with the rights of its Guests group.`,
                Rights.manageMembers,
            ),
            page(
                'shares',
                $localize`Public links`,
                $localize`The links that the space's accounts made for people without an account, to end.`,
                Rights.manageShares,
            ),
            settingsPage(
                'shares',
                $localize`Whether the space's accounts may make public links, how long a link may last, and whether \
it needs a password.`,
                $localize`Public link settings`,
                'shareSettings',
            ),
            ALL_TOKENS_PAGE,
            TOKEN_SETTINGS_PAGE,
        ],
    },
    {
        id: 'connections',
        group: 'server',
        title: $localize`Connections`,
        icon: 'globe',
        description: $localize`Storage outside the libraries (Dropbox, Google Drive, Nextcloud…): whether the server \
may connect to it, and how each kind is set up.`,
        subpages: [
            page(
                'connections',
                $localize`Connections`,
                $localize`The space's and the server's connections, and who uses them.`,
                Rights.libraryConnections,
                Rights.serverConnections,
            ),
            page(
                'setup',
                $localize`Providers`,
                $localize`Each kind of storage this server knows: the app it signs in through, its secret, a test.`,
                Rights.serverSettings,
            ),
            settingsPage('connections', $localize`Which kinds and levels of connections this server allows.`),
        ],
    },
    {
        id: 'tasks',
        group: 'server',
        title: $localize`Background tasks`,
        icon: 'clock',
        description: $localize`What is running now, when each task runs next, the schedules that start them, and \
their logs.`,
        subpages: [
            page(
                'tasks',
                $localize`Tasks`,
                $localize`What is running now and when each task runs next; start or cancel them.`,
                Rights.viewTasks,
            ),
            page(
                'schedules',
                $localize`Schedules`,
                $localize`When the tasks start by themselves.`,
                Rights.scheduleTasks,
            ),
            page('history', $localize`History`, $localize`The tasks' past runs, with their logs.`, Rights.viewTasks),
            SYNC_JOBS_PAGE,
            WEBHOOKS_PAGE,
            settingsPage('tasks', $localize`How long runs and their logs are kept.`),
        ],
    },
    {
        id: 'logs',
        group: 'server',
        title: $localize`Logs`,
        icon: 'docs',
        description: $localize`The messages, warnings and errors the server logged, searchable by text, date and \
severity, and how long they are kept.`,
        subpages: [
            page(
                'entries',
                $localize`Log`,
                $localize`The messages, warnings and errors the server logged, searchable by text, date and severity.`,
                Rights.viewLogs,
            ),
            settingsPage('logs', $localize`How long the log is kept, and whether it's also saved to files.`),
        ],
    },
    {
        id: 'system',
        group: 'server',
        title: $localize`System`,
        icon: 'power',
        description: $localize`The server's version, library folder and ffmpeg, what it does when it starts, how it \
sends e-mail, single sign-on, proxy sign-in, its API and backups.`,
        subpages: [
            page(
                'about',
                $localize`About`,
                $localize`The server's version and mode, its library folder, the ffmpeg it found, and its API \
reference.`,
                Rights.serverSettings,
                Rights.apiDocs,
            ),
            page(
                'installation',
                $localize`Installation`,
                $localize`The first space's library folder, who can open SFE, and ffmpeg, behind the setup code.`,
                Rights.serverSettings,
            ),
            settingsPage(
                'startup',
                $localize`What SFE does when it starts on this computer.`,
                $localize`Start-up`,
                'startup',
            ),
            {
                ...settingsPage(
                    'mail',
                    $localize`How SFE sends e-mail: password resets and notices to accounts.`,
                    $localize`E-mail`,
                    'mail',
                ),
                words: $localize`:search words of the e-mail settings:mail email SMTP address sender password \
Gmail Outlook test message`,
            },
            {
                ...settingsPage(
                    'singleSignOn',
                    $localize`Sign in with an OpenID Connect provider, such as Authentik, Keycloak or Google.`,
                    $localize`Single sign-on`,
                    'single-sign-on',
                ),
                words: $localize`:search words of the single sign-on settings:SSO OIDC OpenID Connect OAuth \
Authentik Authelia Keycloak Pocket ID Zitadel Google provider issuer client secret login`,
            },
            {
                ...settingsPage(
                    'proxySignIn',
                    $localize`Sign in people whom a trusted reverse proxy names in a header, such as Authelia.`,
                    $localize`Proxy sign-in`,
                    'proxy-sign-in',
                ),
                words: $localize`:search words of the proxy sign-in settings:SSO forward auth reverse proxy header \
Remote-User Authelia Authentik nginx Traefik Caddy trusted proxy login`,
            },
            page(
                'maintenance',
                $localize`Maintenance`,
                $localize`A backup of the databases and configuration files.`,
                Rights.backup,
            ),
        ],
    },
];
