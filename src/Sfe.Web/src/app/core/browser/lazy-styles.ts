import { inject, Injectable } from '@angular/core';
import { ConfigService } from '../config.service';

/**
 * The style bundles left out of the first download (`"inject": false` in angular.json), each linked the first time
 * something needs it: `reader` (the text views of formats/ and the help), `editor` (the picture editor), `share` (the
 * page of a share link), `sharing` (the share dialog and the lists of links).
 */
export type StyleBundle = 'reader' | 'editor' | 'share' | 'sharing';

/**
 * Where a bundle goes against the page's styles, so that equal selectors cascade as when it was in styles.css:
 * the reader's before them (`overflow.css`, after it there, must win over its toolbars' items, else a row measured
 * them shrunk and looped), the editor's after them (it restyles the viewer's bars). Checked with
 * agents/tools/bundle-size/css-overlap.mjs.
 */
const FIRST: ReadonlySet<StyleBundle> = new Set(['reader']);

/** Bundles linked or being linked, for the whole page (the links stay in the head). */
const linked = new Map<StyleBundle, Promise<void>>();

/**
 * Links the style bundles the first page doesn't need, and says when one is there: a view waits for its styles
 * before it shows, so it never appears unstyled. The version keeps an old copy from being used after an update (a
 * bundle's name isn't hashed).
 */
@Injectable({ providedIn: 'root' })
export class LazyStyles {
    private readonly config = inject(ConfigService);

    /** Resolves once the bundle is applied (or failed to load: the view then shows without it rather than never). */
    load(bundle: StyleBundle): Promise<void> {
        let done = linked.get(bundle);
        if (!done) {
            done = link(bundle, this.config.config()?.version ?? '');
            linked.set(bundle, done);
        }
        return done;
    }
}

function link(bundle: StyleBundle, version: string): Promise<void> {
    return new Promise((resolve) => {
        const element = document.createElement('link');
        element.rel = 'stylesheet';
        element.href = `${bundle}.css?v=${encodeURIComponent(version)}`;
        element.dataset['styles'] = bundle;
        element.onload = element.onerror = () => resolve();
        const pageStyles = FIRST.has(bundle) ? document.head.querySelector('link[rel="stylesheet"]') : null;
        document.head.insertBefore(element, pageStyles);
    });
}
