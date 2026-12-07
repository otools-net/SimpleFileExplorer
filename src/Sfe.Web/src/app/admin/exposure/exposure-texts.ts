import { helpLink } from '../../help/help-files';
import type { ExposureItem } from '../admin.models';

/** What an item of the exposure check says. */
export interface ExposureLine {
    id: string;
    warning: boolean;
    text: string;
    setting: string | null;
    /** The administration page that changes it, when one does. */
    page: { label: string; params: { section: string; page: string } } | null;
}

/** Spaces & accounts › Public link settings (share-settings.ts). */
const SHARE_SETTINGS = { section: 'access', page: 'shareSettings' };

/** System › Proxy sign-in (proxy-sign-in-settings.ts). */
const PROXY_SIGN_IN = { section: 'system', page: 'proxySignIn' };

/** The items an administration page changes. */
function pageOf(id: string): ExposureLine['page'] {
    const installation = { section: 'system', page: 'installation' };
    if (id === 'https-not-required') return { label: $localize`Use https only…`, params: installation };
    if (id === 'webdav-without-https') return { label: $localize`Use https only…`, params: installation };
    if (id === 'local-name') return { label: $localize`Name on the network…`, params: installation };
    if (id === 'shares-without-https') return { label: $localize`Use https only…`, params: installation };
    if (id === 'shares-on') return { label: $localize`Public link settings…`, params: SHARE_SETTINGS };
    if (id.startsWith('proxy-sign-in-')) return { label: $localize`Proxy sign-in…`, params: PROXY_SIGN_IN };
    return null;
}

/** The help's page on putting SFE on the internet. */
export const EXPOSURE_HELP = helpLink('administration/internet.md');

/** The sentence of each item the server may send (Sfe.Api/Security/ExposureCheck.cs); unknown ids are left out. */
function textOf(item: ExposureItem): string | null {
    const detail = item.detail ?? '';
    switch (item.id) {
        case 'unannounced-proxy':
            return $localize`A reverse proxy brings visitors of ${detail}:address: without saying who they are: SFE \
takes them all for this computer (one sign-in limit for everyone, no secure cookie). Add the forwarding headers to \
the proxy.`;
        case 'http-from-internet':
            return $localize`Visitors of the internet reach SFE over plain http: passwords and cookies travel in \
clear. Put SFE behind a reverse proxy with https.`;
        case 'https-not-required':
            return $localize`Visitors use https, but SFE doesn't require it: the sign-in cookie may still be sent \
over http, and browsers aren't told to keep to https.`;
        case 'any-host':
            return $localize`SFE answers for any host name. Name the ones people use, so that a page elsewhere can't \
reach SFE through a name it controls.`;
        case 'guests':
            return $localize`Visitors who don't sign in may open these spaces as guests: ${detail}:spaces:.`;
        case 'links-followed':
            return $localize`Links in the libraries lead outside them, to change files there too. On a server for \
others, make them read-only.`;
        case 'service-local-system':
            return $localize`The Windows service runs as Local System, which may do anything on this computer. Give \
it an account of its own.`;
        case 'administrators-without-second-step':
            return $localize`${detail}:count: administrators sign in with a password alone. Ask them to turn on a \
second step (My account › Second step at sign-in), or require it of them.`;
        case 'mail-without-tls':
            return $localize`E-mail goes to ${detail}:server: unencrypted: the SMTP password and the reset codes \
cross the network in clear. Choose an encryption (System › E-mail).`;
        case 'local-name':
            return $localize`SFE announces itself on your local network as ${detail}:name:, so every device there \
can see it. If nobody needs this name, turn it off on the installation page.`;
        case 'webdav-on':
            return $localize`These spaces can be opened as a network drive (WebDAV) with an access token: \
${detail}:spaces:. Make sure that only the people who need it have the right to use a space as \
a network drive.`;
        case 'webdav-without-https':
            return $localize`WebDAV is on, but SFE doesn't require https. Over plain http, a network drive sends \
its access token in clear, so anyone on the way can read it. Use https only.`;
        case 'shares-on':
            return $localize`In these spaces, accounts can make public links that people without an account can \
open: ${detail}:spaces:. Make sure that only the groups that need it have the right to share, and end the links \
that nobody needs any more.`;
        case 'shares-without-https':
            return $localize`Public links are on, but SFE doesn't require https. Over plain http, the address of a \
link, its password and the shared files cross the network in clear, so anyone on the way can read them. Use https \
only.`;
        case 'metrics-token':
            return $localize`The metrics page for Prometheus answers anyone who sends its token, from any computer. \
Keep the token secret, and don't let your reverse proxy pass the page to the internet.`;
        case 'old-ffmpeg':
            return $localize`ffmpeg's source dates from ${detail}:year:. Unless the system's updates keep it patched, \
use a newer build: it reads files people upload.`;
        default:
            return proxySignInText(item.id, detail);
    }
}

/** The sentences of proxy sign-in's items (agents/docs/features/proxy-sign-in.md); null for any other id. */
function proxySignInText(id: string, detail: string): string | null {
    switch (id) {
        case 'proxy-sign-in-on':
            return $localize`A trusted proxy can sign people in by naming them in the header ${detail}:header:. Make \
sure that people can reach SFE only through that proxy, and that the proxy removes this header from the requests \
that it receives.`;
        case 'proxy-sign-in-no-proxy':
            return $localize`Proxy sign-in is on, but no proxy is named in the trusted proxies, so SFE ignores the \
header and nobody can sign in this way. Add the proxy's address to the trusted proxies.`;
        case 'proxy-sign-in-broad':
            return $localize`Proxy sign-in trusts whole networks: ${detail}:networks:. Every computer in these \
networks could name any person in the header and be signed in as them. Name only the proxy's own address.`;
        default:
            return null;
    }
}

/** The server's items as lines, warnings first, in the server's order otherwise. */
export function exposureLines(items: readonly ExposureItem[]): ExposureLine[] {
    const lines: ExposureLine[] = [];
    for (const item of items) {
        const text = textOf(item);
        if (text === null) continue;
        lines.push({
            id: item.id,
            warning: item.level === 'warning',
            text,
            setting: item.setting ?? null,
            page: pageOf(item.id),
        });
    }
    return [...lines.filter((line) => line.warning), ...lines.filter((line) => !line.warning)];
}
