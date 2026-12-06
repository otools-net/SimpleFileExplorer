import type { SettingTab } from '../settings-schema';

/**
 * The Single sign-on tab of the settings: the OpenID Connect provider people may sign in with, and what happens to
 * their accounts. Server settings; the client secret is typed apart and never shown
 * (agents/docs/features/single-sign-on.md).
 */

export const SINGLE_SIGN_ON_SETTINGS: SettingTab = {
    id: 'singleSignOn',
    title: $localize`Single sign-on`,
    intro: $localize`People can sign in with an account that they have at an OpenID Connect provider, such as \
Authentik, Authelia, Keycloak or Google. The password form stays on the sign-in page. These settings are the whole \
server's.`,
    groups: [
        {
            title: $localize`Provider`,
            fields: [
                {
                    key: 'singleSignOn.enabled',
                    label: $localize`Offer single sign-on`,
                    type: 'checkbox',
                    hint: $localize`When this is on, the sign-in page shows a button that signs people in with the \
provider.`,
                    help: $localize`A server administrator can always sign in with a password, even when single \
sign-on is on. Single sign-on also needs the server's public address (System › Start-up), because the provider \
sends people back to it.`,
                },
                {
                    key: 'singleSignOn.name',
                    label: $localize`Provider's name`,
                    type: 'text',
                    placeholder: 'Authentik',
                    hint: $localize`The name on the sign-in page's button, as in "Sign in with Authentik".`,
                },
                {
                    key: 'singleSignOn.issuer',
                    label: $localize`Issuer address`,
                    type: 'text',
                    placeholder: 'https://example.com/application/o/sfe/',
                    hint: $localize`The provider's issuer address, which starts with https://. The provider shows it \
on the page of the application that you made for SFE.`,
                    help: $localize`SFE reads the provider's details at this address followed by \
/.well-known/openid-configuration. The provider must name exactly this issuer in its details.`,
                },
                {
                    key: 'singleSignOn.clientId',
                    label: $localize`Client id`,
                    type: 'text',
                    hint: $localize`The client id that the provider gave to SFE's application.`,
                },
                {
                    key: 'singleSignOn.scopes',
                    label: $localize`Scopes`,
                    type: 'text',
                    placeholder: 'openid profile email',
                    hint: $localize`What SFE asks the provider about the person, separated by spaces. SFE always \
asks for openid.`,
                    help: $localize`Add the scope that makes your provider send the person's groups, if it needs one \
(for example groups).`,
                },
            ],
        },
        {
            title: $localize`Accounts`,
            fields: [
                {
                    key: 'singleSignOn.createAccounts',
                    label: $localize`Create accounts at the first sign-in`,
                    type: 'checkbox',
                    hint: $localize`When a person who has no account in SFE signs in, SFE creates one for them.`,
                    help: $localize`A new account is in no space until a group gives it one. Give it one by mapping a \
group of the provider (below), or add the account to a group yourself.`,
                },
                {
                    key: 'singleSignOn.linkByEmail',
                    label: $localize`Link accounts by e-mail address`,
                    type: 'checkbox',
                    hint: $localize`When a person signs in for the first time, SFE links them to the account that \
has the same confirmed e-mail address.`,
                    help: $localize`SFE links the accounts only when the provider says that the address is verified, \
and only when exactly one account has that address. SFE never links a server administrator this way. Turn this on \
only if you trust the provider to check addresses.`,
                },
                {
                    key: 'singleSignOn.groupsClaim',
                    label: $localize`Groups claim`,
                    type: 'text',
                    placeholder: 'groups',
                    hint: $localize`The claim in which the provider lists the person's groups. Leave it empty if SFE \
should not change anyone's groups.`,
                    help: $localize`To map a group of the provider, open a group in a space and type the provider's \
group in its Directory group field. At each sign-in, SFE adds the person to that group or removes them from it. \
Groups without a directory group don't change.`,
                },
            ],
        },
    ],
};
