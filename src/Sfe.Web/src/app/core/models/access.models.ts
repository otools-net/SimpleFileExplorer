export type UserKind = 'user' | 'guest';

export interface SessionAccount {
    id: number;
    userName: string;
    displayName: string | null;
    kind: UserKind;
    isServerAdmin: boolean;
    /** A local account: its password can be changed here (a directory's is changed in the directory). */
    local: boolean;
}

export interface SessionTenant {
    id: number;
    slug: string;
    name: string;
}

/** /api/session: who is signed in, in which space, and what the sign-in page offers. */
export interface SessionInfo {
    user: SessionAccount | null;
    tenant: SessionTenant | null;
    /** The spaces the account can switch to. */
    tenants: SessionTenant[];
    /** Spaces open to visitors without an account. */
    guestTenants: SessionTenant[];
    setupRequired: boolean;
    setupAvailable: boolean;
    canBrowse: boolean;
    /** Only in a sign-in's answer: the password just typed would be refused as a new one (it still works). */
    passwordWeak?: boolean;
    /** Only in a sign-in's answer for an account with a second step: the ticket to send with its code. */
    secondStep?: string | null;
    /** Only with `secondStep`: the account answers it with an authenticator app's code (or a recovery code). */
    secondStepCode?: boolean;
    /** Only with `secondStep`: the account answers it with one of its passkeys. */
    secondStepPasskey?: boolean;
    /** The sign-in page offers passkeys: some account has one, and they work at this address. */
    passkeys?: boolean;
    /** The server mails codes to reset a forgotten password: the sign-in page offers it. */
    passwordResetByMail?: boolean;
    /** An administrator asked the account for a new password: nothing else answers until it changes it. */
    passwordChangeRequired?: boolean;
    /**
     * The sign-in page offers single sign-on: the provider's name for its button (empty for a generic one); null when
     * it doesn't.
     */
    singleSignOn?: string | null;
    /**
     * Only in the answer of signing out of a session that a trusted proxy opened: the proxy's sign-out page, where the
     * browser goes next; null when none is set.
     */
    signOutAddress?: string | null;
}

/**
 * none = the install belongs to this version; the others keep everything but the update page closed (503
 * `migration-required`).
 */
export type MigrationStatus = 'none' | 'required' | 'running' | 'failed' | 'newer' | 'unavailable';

/** A version of CHANGELOG.md: its sections (Added, Changed, Fixed), each item in the changelog's Markdown. */
export interface ChangelogEntry {
    version: string;
    sections: { title: string; items: string[] }[];
}

/** A setting of the installation page; `locked` when the server's environment (variables, command line) decides it. */
export interface InstallationField {
    value: string | null;
    locked: boolean;
    lockedBy: string | null;
}

/** /api/installation: the library folder, listening address and ffmpeg of the server. */
export interface InstallationView {
    root: InstallationField;
    rootExists: boolean;
    urls: InstallationField;
    port: number;
    /** Listens for other devices of the network, not only this computer. */
    network: boolean;
    ffmpegPath: InstallationField;
    ffmpegFound: string | null;
    ffmpegVersion: string | null;
    /** The address saved applies once SFE starts again. */
    restartRequired: boolean;
    /** `Sfe:Mode` as configured; a null value = not chosen yet (missing from older servers). */
    mode?: InstallationField;
    /** The mode the server works in: without one configured, Local. */
    modeInEffect?: ServerMode;
    /** The visitor is on the server's own computer: only they may choose Local. */
    onThisComputer?: boolean;
    /**
     * "Use https only" (`Sfe:Security:RequireHttps`, `True` / `False` / null), read at start (missing from older
     * servers).
     */
    requireHttps?: InstallationField | null;
    /** The name on the local network (`sfe.local`), and what the announcer does (missing from older servers). */
    localName?: LocalNameView | null;
}

/**
 * What the name announcer does since the server started, or why it doesn't announce the name: off, the name isn't a
 * DNS label, a container, a Local server, no address of the local network, checking the name, announced, another
 * device uses the name, the mDNS port can't be used.
 */
export type LocalNameState =
    | 'off'
    | 'invalidName'
    | 'container'
    | 'localMode'
    | 'noLocalNetwork'
    | 'starting'
    | 'announced'
    | 'conflict'
    | 'failed';

/** `Sfe:LocalName:Enabled` (`True` / `False` / null) and `Sfe:LocalName:Name` (null = `sfe`), both read at start. */
export interface LocalNameView {
    enabled: InstallationField;
    name: InstallationField;
    state: LocalNameState;
}

/** How the server is used: on this computer by its administrators, or by other people over the network. */
export type ServerMode = 'local' | 'external';

export interface InstallationGrant {
    /** Sent back in `X-SFE-Installation` for an hour. */
    token: string;
    settings: InstallationView;
}

export interface SetupInput {
    code: string;
    userName: string;
    password: string;
    displayName?: string | null;
    libraryName?: string | null;
    /** Sign the administrator in at once in the browser SFE opens when it starts (server setting `fastSignIn`). */
    fastSignIn?: boolean;
}

/** Sets a group's or an account's level at a folder; `level` null removes its rule there. */
export interface FolderRuleChange {
    path: string;
    groupId: number | null;
    userId: number | null;
    level: FolderLevel | null;
}

export interface FolderAccessEntry {
    groupId: number | null;
    userId: number | null;
    name: string;
    /** A group's level there; an account's own rule's (null: its groups decide). */
    level: FolderLevel | null;
    /** From a rule on this very folder. */
    explicit: boolean;
    /** May browse the folder, all things counted. */
    sees: boolean;
    /** May change its files. */
    changesFiles: boolean;
}

/** What a folder lets a subject do in it: `write` includes `read`; only `write` lets its files on disk change. */
export type FolderLevel = 'hidden' | 'read' | 'write';

export interface Membership {
    tenantId: number;
    groupId: number;
    group: string;
}

export interface UserInput {
    userName: string;
    displayName?: string | null;
    /** Required for a new account; null keeps the current one. */
    password?: string | null;
    kind: UserKind;
    isServerAdmin: boolean;
    disabled: boolean;
    groupIds?: number[] | null;
    unlock?: boolean;
    /** The account's e-mail address, confirmed at once; empty removes it; null or left out keeps it. */
    email?: string | null;
    /** With `password`: the account must choose its own at the next sign-in (never a guest account). */
    askPasswordChange?: boolean;
}

export interface GroupInput {
    name: string;
    externalName?: string | null;
    /** Empty for none; null keeps the current one. */
    homeFolder?: string | null;
    rights?: string[] | null;
    memberIds?: number[] | null;
}

export interface TenantAccess {
    id: number;
    name: string;
    guestAccess: boolean;
    /** The server lets spaces open to visitors without an account (Sfe:Security:AnonymousGuests). */
    anonymousGuestsAllowed: boolean;
    disabledRights: string[];
}

export interface TenantInput {
    name: string;
    slug?: string | null;
    root?: string | null;
    guestAccess: boolean;
    disabled: boolean;
    disabledRights?: string[] | null;
}
