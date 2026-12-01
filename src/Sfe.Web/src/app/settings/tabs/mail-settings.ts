import type { SettingTab } from '../settings-schema';

/**
 * The E-mail tab of the settings: how the server sends mail (password resets, notices to accounts). Server settings;
 * the SMTP password is typed apart and never shown (agents/docs/features/mail.md).
 */

export const MAIL_SETTINGS: SettingTab = {
    id: 'mail',
    title: $localize`E-mail`,
    intro: $localize`SFE sends e-mail to accounts that have an address: a code to reset a forgotten password, and a \
notice when their sign-in details change. These settings are the whole server's.`,
    groups: [
        {
            title: $localize`Sending`,
            fields: [
                {
                    key: 'mail.transport',
                    label: $localize`Send e-mail`,
                    type: 'select',
                    options: [
                        ['none', $localize`:send e-mail:Never`],
                        ['smtp', $localize`Through an SMTP server`],
                        ['folder', $localize`Write each message to a file`],
                    ],
                    hint: $localize`An SMTP server: your provider's, your router's or a relay. Files: for tests, or \
another program sending them.`,
                    help: $localize`Files are written as .eml to the folder the server's configuration names \
(data/mail unless it says otherwise). They hold reset codes: only the server's account can read them.`,
                },
                {
                    key: 'mail.fromAddress',
                    label: $localize`Sender's address`,
                    type: 'text',
                    placeholder: 'sfe@example.com',
                    hint: $localize`The address the messages come from. Most providers only accept their account's \
own.`,
                },
                {
                    key: 'mail.fromName',
                    label: $localize`Sender's name`,
                    type: 'text',
                    placeholder: 'SFE',
                    hint: $localize`The name mail programs show for the sender.`,
                },
            ],
        },
        {
            title: $localize`Password resets`,
            fields: [
                {
                    key: 'mail.resetFor',
                    label: $localize`Reset by e-mail`,
                    type: 'select',
                    options: [
                        ['everyone', $localize`For every account`],
                        ['users', $localize`For every account except server administrators`],
                        ['nobody', $localize`:password resets by e-mail:Never`],
                    ],
                    hint: $localize`Which accounts can reset a forgotten password with a code that SFE mails to their \
address.`,
                    help: $localize`An account also needs a confirmed address, and its password must be kept by SFE, \
not by a sign-in directory. A reset doesn't skip the second step at sign-in. A server administrator can always \
recover their account with a code shown on the server's console.`,
                },
                {
                    key: 'mail.publicAddress',
                    label: $localize`SFE's address for links`,
                    type: 'text',
                    placeholder: 'https://files.example.com/',
                    hint: $localize`The address where people open SFE. With it, the reset messages also carry a link; \
without it, they carry the code only.`,
                    help: $localize`SFE never takes this address from a request, because a stranger could then make \
the links point at their own server. Use the address that people type in their browser, with https://.`,
                },
            ],
        },
        {
            title: $localize`SMTP server`,
            fields: [
                {
                    key: 'mail.host',
                    label: $localize`Server`,
                    type: 'text',
                    placeholder: 'smtp.example.com',
                    hint: $localize`The SMTP server's name, as your provider gives it.`,
                },
                {
                    key: 'mail.port',
                    label: $localize`Port`,
                    type: 'number',
                    min: 1,
                    max: 65535,
                    hint: $localize`587 for most providers, 465 for some, 25 for a relay on your network.`,
                },
                {
                    key: 'mail.security',
                    label: $localize`Encryption`,
                    type: 'select',
                    options: [
                        ['auto', $localize`By the port`],
                        ['startTls', 'STARTTLS'],
                        ['tls', 'TLS'],
                        ['none', $localize`:mail encryption:None`],
                    ],
                    hint: $localize`“By the port”: TLS on 465, STARTTLS on any other. A server that can't encrypt \
is refused unless None is chosen.`,
                    help: $localize`Choose None only for a relay on this computer or its network: the password and \
the messages, reset codes included, would cross the network unencrypted.`,
                },
                {
                    key: 'mail.userName',
                    label: $localize`User name`,
                    type: 'text',
                    hint: $localize`The SMTP account, often your e-mail address. Empty: the server takes mail without \
signing in.`,
                },
            ],
        },
    ],
};
