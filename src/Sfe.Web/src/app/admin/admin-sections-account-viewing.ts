import { Rights } from '../core/rights';
import { MY_TOKENS_PAGE } from '../tokens/token-pages';
import { AdminSection, page, settingsPage } from './admin-section.models';

/** The sections of the groups Account (My account) and Viewing (interface, playback). */
export const ACCOUNT_VIEWING_SECTIONS: AdminSection[] = [
    {
        id: 'account',
        group: 'account',
        title: $localize`My account`,
        icon: 'user',
        description: $localize`Your own settings, kept by the server for every device you sign in on, and your \
password.`,
        subpages: [
            page(
                'preferences',
                $localize`:administration page:Settings`,
                $localize`Your own settings, used instead of the space's, on every device you sign in on.`,
                Rights.ownPreferences,
            ),
            page('password', $localize`Password`, $localize`The password you sign in with.`, Rights.ownPassword),
            {
                ...page(
                    'email',
                    $localize`E-mail`,
                    $localize`Your e-mail address, which receives the code that resets a forgotten password.`,
                    Rights.ownPassword,
                ),
                words: $localize`:search words of the account's e-mail address:email mail address`,
            },
            {
                ...page(
                    'second-step',
                    $localize`Second step at sign-in`,
                    $localize`A code from an authenticator app on your phone, asked after your password, and its \
recovery codes.`,
                    Rights.ownPassword,
                ),
                words: $localize`:search words of the second step at sign-in:2FA TOTP MFA two-factor two-step \
authentication one-time code`,
            },
            {
                ...page(
                    'passkeys',
                    $localize`Passkeys`,
                    $localize`Sign in with your phone, your computer or a security key, without your password.`,
                    Rights.ownPassword,
                ),
                words: $localize`:search words of passkeys:passkey WebAuthn FIDO2 security key fingerprint face \
passwordless`,
            },
            page(
                'connections',
                $localize`Connections`,
                $localize`Your own storage elsewhere (Dropbox, Google Drive, Nextcloud…), seen only by you.`,
                Rights.ownConnections,
            ),
            page(
                'links',
                $localize`Share links`,
                $localize`The public links that you made, and the links that you gave to external players.`,
                Rights.externalPlayer,
                Rights.share,
            ),
            MY_TOKENS_PAGE,
        ],
    },
    {
        id: 'interface',
        group: 'viewing',
        title: $localize`Interface`,
        icon: 'theme',
        description: $localize`Colours, listings and the search box: the defaults of the space and of the server.`,
        subpages: [
            settingsPage(
                'appearance',
                $localize`The default theme, this browser's own theme, and how text files read.`,
                $localize`Appearance`,
                'appearance',
            ),
            settingsPage(
                'browsing',
                $localize`How many items a listing loads, the pictures on folders, and the resolutions and durations \
shown.`,
                $localize`Browsing`,
                'browsing',
            ),
            settingsPage(
                'search',
                $localize`How many results a search loads, how it's put into words as you type, and which searches \
are remembered.`,
                $localize`Search`,
                'search',
            ),
            {
                ...settingsPage(
                    'branding',
                    $localize`The server's name, logo and accent colour, and the picture behind the sign-in page.`,
                    $localize`Branding`,
                    'branding',
                ),
                words: $localize`:search words of the branding settings:brand logo name title colour color accent \
background sign-in login picture image custom`,
            },
        ],
    },
    {
        id: 'playback',
        group: 'viewing',
        title: $localize`Playback`,
        icon: 'play',
        description: $localize`The video player, an app to open videos in, and how videos reach the browser: from a \
data server, or converted by this one.`,
        subpages: [
            settingsPage(
                'player',
                $localize`The player's jumps and loop, and the app the viewer's ▶ button opens videos and audio in.`,
                $localize`Player`,
                'player',
            ),
            settingsPage(
                'streaming',
                $localize`Where files are streamed from, and how the server converts the videos a browser can't play.`,
                $localize`Streaming`,
                'streaming',
            ),
            page(
                'streams',
                $localize`Video streams`,
                $localize`The videos the server is converting now, in every space, and who is watching them.`,
                Rights.viewStreams,
            ),
        ],
    },
];
