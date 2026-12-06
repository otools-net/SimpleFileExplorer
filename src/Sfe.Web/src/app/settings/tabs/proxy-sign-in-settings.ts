import type { SettingTab } from '../settings-schema';

/**
 * The Proxy sign-in tab of the settings: a reverse proxy that signs people in itself (Authelia, Authentik…) names the
 * person in a header, which SFE believes only from the trusted proxies of its configuration. Server settings
 * (agents/docs/features/proxy-sign-in.md).
 */

export const PROXY_SIGN_IN_SETTINGS: SettingTab = {
    id: 'proxySignIn',
    title: $localize`Proxy sign-in`,
    intro: $localize`A reverse proxy that signs people in itself, such as Authelia or Authentik, can tell SFE who \
the person is in a request header. SFE believes the header only when the request comes from a trusted proxy, which \
you name in the server's configuration. These settings are the whole server's.`,
    groups: [
        {
            title: $localize`Headers`,
            fields: [
                {
                    key: 'proxySignIn.enabled',
                    label: $localize`Sign in people that the proxy names`,
                    type: 'checkbox',
                    hint: $localize`When this is on, a request from a trusted proxy that names a person in the user \
header signs that person in.`,
                    help: $localize`The proxy's address must be in Sfe:Security:TrustedProxies in the server's \
configuration. SFE ignores the header in requests from any other address. People must reach SFE only through the \
proxy, and the proxy must remove these headers from the requests that it receives. A server administrator is never \
signed in by the header and always signs in with a password.`,
                },
                {
                    key: 'proxySignIn.userHeader',
                    label: $localize`User header`,
                    type: 'text',
                    placeholder: 'Remote-User',
                    hint: $localize`The header in which the proxy sends the person's user name.`,
                    help: $localize`Authelia sends Remote-User. Authentik sends X-authentik-username.`,
                },
                {
                    key: 'proxySignIn.emailHeader',
                    label: $localize`E-mail header`,
                    type: 'text',
                    placeholder: 'Remote-Email',
                    hint: $localize`The header in which the proxy sends the person's e-mail address. Leave it empty \
if the proxy doesn't send one.`,
                },
                {
                    key: 'proxySignIn.nameHeader',
                    label: $localize`Name header`,
                    type: 'text',
                    placeholder: 'Remote-Name',
                    hint: $localize`The header in which the proxy sends the person's full name. Leave it empty if the \
proxy doesn't send one.`,
                },
            ],
        },
        {
            title: $localize`Accounts`,
            fields: [
                {
                    key: 'proxySignIn.createAccounts',
                    label: $localize`Create accounts at the first visit`,
                    type: 'checkbox',
                    hint: $localize`When the proxy names a person who has no account in SFE, SFE creates one with \
that name.`,
                    help: $localize`When this is off, the person must already have an account with the same name in \
SFE. A new account is in no space until a group gives it one.`,
                },
                {
                    key: 'proxySignIn.groupsHeader',
                    label: $localize`Groups header`,
                    type: 'text',
                    placeholder: 'Remote-Groups',
                    hint: $localize`The header in which the proxy lists the person's groups. Leave it empty if SFE \
should not change anyone's groups.`,
                    help: $localize`The groups can be separated by commas or by the | sign. To map a group of the \
proxy, open a group in a space and type the proxy's group in its Directory group field.`,
                },
                {
                    key: 'proxySignIn.signOutAddress',
                    label: $localize`Sign-out address`,
                    type: 'text',
                    placeholder: 'https://example.com/logout',
                    hint: $localize`The page that signs people out of the proxy. SFE opens it when a person signs out \
of SFE.`,
                    help: $localize`Without it, the proxy signs the person in to SFE again at once, because they are \
still signed in to the proxy.`,
                },
            ],
        },
    ],
};
