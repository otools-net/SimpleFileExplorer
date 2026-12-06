import type { KeepAliveMethod, KeepAliveMode } from '../core/models/models';
import type { StreamingMode } from '../core/models/config.models';

/** A folder kept alive (api/keep-alive). */
export interface KeepAliveFolder {
    /** Relative to the library root; empty for the root itself. */
    path: string;
    /** The library folder itself; the others are the more folders of the settings. */
    isRoot: boolean;
    /** Null until the first ping looked. */
    isNetwork: boolean | null;
    lastPing: string | null;
    durationMilliseconds: number | null;
    /** Why the last ping failed; null when it worked. */
    error: string | null;
    failingSince: string | null;
    /** A ping is still blocked on the folder. */
    waiting: boolean;
    /** How the last ping was made; null: none yet. */
    method: KeepAliveMethod | null;
}

export interface KeepAliveView {
    mode: KeepAliveMode;
    intervalSeconds: number;
    /** How the library folder is to be pinged (more folders are always read). */
    method: KeepAliveMethod;
    folders: KeepAliveFolder[];
}

/** A video being converted for a viewer. */
export interface StreamActivity {
    id: string;
    /** Relative to its library's root. */
    path: string;
    viewer: { library: string; user: string | null; address: string | null };
    /** Position (seconds) the conversion started from. */
    start: number;
    transcoded: boolean;
    started: string;
    /** Sent so far. */
    bytes: number;
}

export interface StreamingStatus {
    /** ffmpeg was found and streaming is on in this library. */
    available: boolean;
    mode: StreamingMode;
    /** Videos the whole server converts at once. */
    maxStreams: number;
    streams: StreamActivity[];
}

/** `api/system/info`: what the server administrators see in System › About. */
export interface SystemInfo {
    /** Full path of the library root on the server. */
    root: string;
    /** `path` null: not found where `configured` says. */
    ffmpeg: { configured: string; path: string | null; version: string | null };
}

/** One thing the exposure check found (`api/system/exposure`, Sfe.Api/Security/ExposureCheck.cs). */
export interface ExposureItem {
    id: string;
    level: 'warning' | 'notice';
    /** What it was found on: the proxy's public address, the spaces open to guests, the year of ffmpeg's source. */
    detail?: string | null;
    /** The configuration key that changes it. */
    setting?: string | null;
}

/** `api/system/exposure`: empty when nothing was found. */
export interface ExposureReport {
    items: ExposureItem[];
}

/** `api/mail`: how the server sends e-mail (its settings are `mail.*` of the settings). */
export interface MailStatus {
    transport: 'none' | 'smtp' | 'folder';
    /** What is missing for mail to go; null when it can, or when it is off. */
    problem: string | null;
    /** Where the SMTP password comes from; never the password. */
    password: 'none' | 'page' | 'configuration';
    /** Where the `folder` transport writes, on the server's disk. */
    folder: string | null;
}

/** `api/mail/test`: sent, or the SMTP server's answer. */
export interface MailTestResult {
    sent: boolean;
    error: string | null;
}

/** `GET api/sso`: where single sign-on stands (agents/docs/features/single-sign-on.md). */
export interface SingleSignOnStatus {
    /** The sign-in page offers the provider's button now. */
    on: boolean;
    /** Why nobody can sign in with the provider; null when they can. */
    problem: string | null;
    /** Where the client secret comes from; never the secret. */
    secret: 'none' | 'page' | 'configuration';
    /** The address to register at the provider; null without the server's public address. */
    redirectUri: string | null;
    /** The configuration lets the provider be on this computer or its network. */
    privateAddresses: boolean;
}

/** `POST api/sso/test`: the checks that passed, and the one that failed. */
/** `api/proxy-sign-in`: where proxy sign-in stands, and what the administrator's own request showed. */
export interface ProxySignInStatus {
    /** A trusted proxy's header signs people in now. */
    on: boolean;
    /** Why nobody can sign in that way; null when they can. */
    problem: string | null;
    /** The proxies trusted (the configuration's Sfe:Security:TrustedProxies). */
    trustedProxies: string[];
    /** Those of them that are whole networks of many computers. */
    broad: string[];
    /** The address this request came from, before any forwarding header. */
    peer: string | null;
    /** That address is a trusted proxy. */
    peerTrusted: boolean;
    /** What the headers of this request named (from a trusted proxy only). */
    person: { name: string; email: string | null; displayName: string | null; groups: string[] } | null;
}

export interface SingleSignOnTestResult {
    ok: boolean;
    error: string | null;
    passed: string[];
}

/** `api/access/getting-started`: the checklist's items the session sees, in order (getting-started-items.ts). */
export interface GettingStartedView {
    items: { id: string; done: boolean }[];
}
