import { computed, inject, Injectable, signal } from '@angular/core';
import { Api, API_BASE } from './api/api.service';
import { formatDuration, formatResolution } from './format';
import { ClientConfig, StreamProbe } from './models/config.models';
import { atPlace } from './connection-place';
import { ConnectionPlace } from './models/connection.models';
import { LibraryItem } from './models/models';
import { encodePath } from './paths';
import { setArchives, setFlashMovies, setTextExtensions } from '../formats/formats';

/** The links of the files, built from the configuration (data server, external player). */
/** The mark on the preview of an image or video saying whether it is high resolution. */
export interface ResolutionMark {
    label: string;
    high: boolean;
    /** The hint: the resolution and the threshold. */
    title: string;
}

export interface Urls {
    /** Direct link to the file: the data server when configured, the API otherwise. */
    file(path: string): string;
    download(path: string): string;
    /**
     * The file from this server even with a data server: the editor draws it on a canvas, which a picture of another
     * origin would taint (nothing could be read back from it).
     */
    original(path: string): string;
    /** Not cached by the browser (the server keeps them on disk), so the URL needs no version. */
    thumbnail(path: string): string;
    /**
     * The JPEG the server makes of a HEIC or RAW picture (`isConvertedPicture`); a connection's file has none, so its
     * thumbnail stands in.
     */
    picture(path: string): string;
    /** Versioned (the trickplay's `version`), so the browser may cache the sheets. */
    trickplaySheet(path: string, index: number, version: number): string;
    /** The video player alone, in a page of its own; `start`: position in seconds. */
    player(path: string, start?: number): string;
    /** A file in its viewer, in a page of its own (formats with `page`: text...). */
    view(path: string): string;
    /**
     * Link opening a file in the external player app (`config.externalPlayer`, e.g. `vlc://{url}`), with `fileUrl` (the
     * file's full address) in place of `{url}` (`{encodedUrl}`: percent-encoded); null when there is none. The address
     * is a link of its own (ConfigService.openExternal): the player fetches it without this browser's session.
     */
    external(fileUrl: string): string | null;
    /** Name of the external player, for its buttons. */
    externalName: string | null;
    /**
     * The video converted by the server from `start` seconds (`config.streaming`); `id` names the player asking,
     * `audio` the sound track (from 0; the first when null).
     */
    stream(path: string, start: number, id: string, audio?: number | null): string;
}

/**
 * A video played converted by the server (`config.streaming`), for a player: it asks for the conversion from a
 * position, and again from another one to seek beyond what arrived. Made by `ConfigService.videoStream`.
 */
export interface VideoStream {
    /** Every video plays converted, not only those the browser can't play. */
    always: boolean;
    /**
     * The conversion from `start` seconds on, with the sound track `audio` (from 0; the first when null); each
     * player's own (a new one replaces its previous on the server).
     */
    url(start: number, audio?: number | null): string;
    /** Whether the server can convert it, and its length; null when it can't. */
    probe(): Promise<StreamProbe | null>;
}

const PLACEHOLDERS = /\{(url|encodedUrl)\}/g;

/**
 * The file's address on the data server: `{url}` = the path, each segment encoded (slashes kept), `{encodedUrl}` =
 * the whole path encoded (slashes too, for a query string); a server address without either gets `/` + the path.
 */
export function dataServerUrl(dataServer: string, path: string): string {
    return dataServer.search(PLACEHOLDERS) >= 0
        ? dataServer.replace(PLACEHOLDERS, (_, name) => (name === 'url' ? encodePath(path) : encodeURIComponent(path)))
        : `${dataServer}/${encodePath(path)}`;
}

/** The files saved over in this tab, and when (a number for their addresses). */
const savedTimes = new Map<string, number>();

/** The file `path` was saved over in this tab (the picture editor): its addresses change, so it is fetched again. */
export function markSaved(path: string, modified: string): void {
    savedTimes.set(path, Date.parse(modified) || Date.now());
}

/**
 * The app's own address of a file, marked (`?v=`) once it was saved over in this tab: the answers for pictures are
 * not kept, but an `<img>` whose address doesn't change isn't fetched again, so a picture saved over would keep
 * showing as it was. Other addresses, and a data server's, stay as they are.
 */
export function withVersion(url: string, item: { path: string }): string {
    const time = savedTimes.get(item.path);
    return time === undefined || !url.startsWith(API_BASE) ? url : `${url}${url.includes('?') ? '&' : '?'}v=${time}`;
}

/** `place`: the connection shown, whose files have addresses of their own (`api/v1/connections/{id}/…`). */
export function createUrls(config: ClientConfig, place: ConnectionPlace | null = null): Urls {
    const dataServer = config.dataServer;
    const base = place ? `${API_BASE}connections/${place.id}/` : API_BASE;
    const raw = (path: string) => `${base}files/raw/${encodePath(path)}`;
    const file = (path: string) => (dataServer ? dataServerUrl(dataServer, path) : raw(path));
    // The pages of their own carry the connection with the path.
    const page = (path: string): Record<string, string> => (place ? { path, c: String(place.id) } : { path });
    return {
        file,
        download: (path) => `${raw(path)}?download=true`,
        original: raw,
        thumbnail: (path) => `${base}thumbnails/${encodePath(path)}`,
        picture: (path) => (place ? `${base}thumbnails/${encodePath(path)}` : `${base}pictures/${encodePath(path)}`),
        trickplaySheet: (path, index, version) =>
            `${API_BASE}trickplay/files/${encodePath(path)}?sheet=${index}&v=${version}`,
        player: (path, start = 0) => {
            const query = new URLSearchParams(page(path));
            if (start >= 1) query.set('t', String(Math.floor(start)));
            return `player?${query}`;
        },
        view: (path) => `view?${new URLSearchParams(page(path))}`,
        external: (url) => {
            const template = config.externalPlayer?.url;
            if (!template) return null;
            return /\{(url|encodedUrl)\}/.test(template)
                ? template.replace(/\{(url|encodedUrl)\}/g, (_, name) =>
                      name === 'url' ? url : encodeURIComponent(url),
                  )
                : template + url;
        },
        externalName: config.externalPlayer?.name ?? null,
        stream: (path, start, id, audio) => {
            const t = String(Math.max(0, Math.round(start * 1000) / 1000));
            // A connection's route has the connection's id in its path: the player is `player` there.
            const query = new URLSearchParams(place ? { path, t, player: id } : { path, t, id });
            if (audio && !place) query.set('audio', String(audio));
            return `${base}streaming/play?${query}`;
        },
    };
}

/**
 * The client configuration (/api/config): loaded once at start, again after the settings are saved. Everything
 * derived from it (links, feature switches) follows the `config` signal.
 */
@Injectable({ providedIn: 'root' })
export class ConfigService {
    private readonly api = inject(Api);

    private readonly loaded = signal<ClientConfig | null>(null);

    /** The connection the listing shows (`?c=`); null for the library. Set by the pages showing its files. */
    readonly place = signal<ConnectionPlace | null>(null);

    /** Null until loaded; as `atPlace` makes it while a connection is shown. */
    readonly config = computed(() => {
        const config = this.loaded();
        return config ? atPlace(config, this.place()) : null;
    });
    readonly urls = computed(() => {
        const config = this.config();
        return config ? createUrls(config, this.place()) : null;
    });
    /** The addresses of the library's files, wherever the listing is (quick links). */
    readonly libraryUrls = computed(() => {
        const config = this.loaded();
        return config ? createUrls(config) : null;
    });

    /** The library's name, wherever the listing is (the folder picker, the places of a transfer). */
    readonly libraryName = computed(() => this.loaded()?.rootName || 'Library');

    /** What the session may do in the library: the rights of /api/config. */
    readonly rights = computed(() => new Set(this.config()?.rights ?? []));
    /** The signed-in account; null for a visitor without one (or before loading). */
    readonly user = computed(() => this.config()?.user ?? null);
    readonly tenant = computed(() => this.config()?.tenant ?? null);

    /**
     * Loads (or reloads) the configuration; rejects when the server can't be reached, or (after opening the sign-in
     * page) when the session may not browse.
     */
    async load(): Promise<ClientConfig> {
        const config = await this.api.config();
        this.loaded.set(config);
        setTextExtensions(config.textExtensions);
        setFlashMovies(config.flash);
        setArchives(config.archives);
        this.api.tenantId = config.tenant?.id ?? null;
        return config;
    }

    /** Forgets the configuration of the session that just ended or changed (signing in or out, another library). */
    clear(): void {
        this.loaded.set(null);
        this.place.set(null);
        this.api.tenantId = null;
    }

    /** The session has `right` in the library (e.g. `tags.assign`): what it doesn't have is hidden. */
    can(right: string): boolean {
        return this.rights().has(right);
    }

    /** The session has `right` in the library itself, even while a connection is listed (the folder picker). */
    canInLibrary(right: string): boolean {
        return this.loaded()?.rights.includes(right) ?? false;
    }

    /** The session has one of `rights`. */
    canAny(rights: readonly string[]): boolean {
        const granted = this.rights();
        return rights.some((right) => granted.has(right));
    }

    /**
     * Opens a file in the external player app. The player fetches the file itself, without this browser's session: it
     * gets a link of its own, valid for a while (Player:LinkLifetimeMinutes); a data server needs none.
     */
    async openExternal(path: string): Promise<void> {
        const link = await this.externalLink(path);
        if (link) window.location.assign(link);
    }

    /** The link opening `path` in the external player app (see `openExternal`); null when there is none. */
    async externalLink(path: string): Promise<string | null> {
        const config = this.value;
        if (!config.externalPlayer) return null;
        const fileUrl = config.dataServer
            ? new URL(dataServerUrl(config.dataServer, path), document.baseURI).href
            : new URL((await this.api.fileLink(path)).url, document.baseURI).href;
        return this.links.external(fileUrl);
    }

    /**
     * `path` played converted by the server, for one player (`VideoPlayerComponent.stream`); null when the server
     * doesn't convert videos for this session.
     */
    videoStream(path: string): VideoStream | null {
        const streaming = this.config()?.streaming;
        if (!streaming) return null;
        // Not crypto.randomUUID: plain-http LAN pages aren't secure contexts. It only tells this player's streams
        // apart.
        const id = Math.random().toString(36).slice(2) + Date.now().toString(36);
        return {
            always: streaming.always,
            url: (start, audio) => this.links.stream(path, start, id, audio),
            probe: () => this.probe(path).catch(() => null),
        };
    }

    /** The loaded configuration, for code that only runs once it is there. */
    get value(): ClientConfig {
        const config = this.config();
        if (!config) throw new Error('The configuration is not loaded yet.');
        return config;
    }

    /** The addresses of the files where the listing is, for code that only runs once the configuration is loaded. */
    get links(): Urls {
        const urls = this.urls();
        if (!urls) throw new Error('The configuration is not loaded yet.');
        return urls;
    }

    /** The addresses of the library's files (`libraryUrls`), once the configuration is loaded. */
    get libraryLinks(): Urls {
        const urls = this.libraryUrls();
        if (!urls) throw new Error('The configuration is not loaded yet.');
        return urls;
    }

    /**
     * The resolution of an image or video to show ("1920×1080"); empty when unknown or turned off
     * (Browse:ShowResolution).
     */
    resolution(item: LibraryItem): string {
        return this.config()?.showResolution ? formatResolution(item.width, item.height) : '';
    }

    /**
     * The duration of a video or audio file to show ("1:23:45"); empty when unknown or turned off
     * (Browse:ShowDuration).
     */
    duration(item: LibraryItem): string {
        return this.config()?.showDuration && item.duration ? formatDuration(item.duration) : '';
    }

    /**
     * The HR/LR mark of an image or video: high resolution when its shorter side reaches the threshold of its kind
     * (Browse:ImageHighResolutionPixels / VideoHighResolutionPixels), so a portrait photo counts like a landscape one;
     * null when the marks are off (Browse:ResolutionMark), for other kinds, or when the index does not know the
     * resolution.
     */
    resolutionMark(item: LibraryItem): ResolutionMark | null {
        const thresholds = this.config()?.resolutionMark;
        const threshold =
            item.kind === 'image' ? thresholds?.image : item.kind === 'video' ? thresholds?.video : undefined;
        if (!threshold || !item.width || !item.height) return null;
        const high = Math.min(item.width, item.height) >= threshold;
        const size = formatResolution(item.width, item.height);
        return high
            ? {
                  label: $localize`:mark of a high-resolution picture or video:HR`,
                  high,
                  title: $localize`High resolution: ${size}:size: \
(at least ${threshold}:threshold: pixels on the shorter side).`,
              }
            : {
                  label: $localize`:mark of a low-resolution picture or video:LR`,
                  high,
                  title: $localize`Low resolution: ${size}:size: \
(under ${threshold}:threshold: pixels on the shorter side).`,
              };
    }

    /**
     * Images over `Thumbnails:LargeImageKilobytes` are shown through their thumbnail (in the viewer: until the
     * original has loaded). Without thumbnails (disabled, no ffmpeg) the original is all there is.
     */
    isLargeImage(item: LibraryItem): boolean {
        const config = this.value;
        return item.kind === 'image' && config.features.thumbnails && (item.size ?? 0) > config.largeImageSize;
    }

    private probe(path: string): Promise<StreamProbe> {
        const place = this.place();
        return place ? this.api.streamProbe(path, place.id) : this.api.streamProbe(path);
    }
}
