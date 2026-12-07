/**
 * Makes a document rendered from a file (a Word document, office-previews.md) safe to show: nothing in it runs, and
 * nothing in it fetches from another site (agents/docs/development/fully-local.md). Applied to the rendered elements
 * before they are put in the page; the page's Content-Security-Policy refuses the same things again.
 */

/** Elements that run something, load something or send something: removed with what they hold. */
const DROPPED =
    'script, noscript, iframe, frame, frameset, object, embed, applet, link, meta, base, form, input, button, ' +
    'textarea, select, audio, video, source, track, portal';

/** Attributes holding an address that the browser would load. */
const LOADED = new Set(['src', 'srcset', 'href', 'xlink:href', 'poster', 'background', 'data', 'action', 'formaction']);

/** An address of the document itself: a picture inside it (data:, blob:) or a place in it (#). */
const OWN = /^\s*(data:image\/|blob:|#)/i;

/** A link a person may follow, in a tab of its own. */
const FOLLOWED = /^\s*(https?:|mailto:)/i;

/** `url(…)` in a style naming anything but the document itself. */
const OUTSIDE_URL = /url\(\s*(?!['"]?\s*(?:data:image\/|blob:|#))[^)]*\)/gi;
const IMPORT = /@import[^;]*;?/gi;

/** Removes from `root` (in place) what could run or reach another site; links open in a tab of their own. */
export function sanitiseRendered(root: Element): void {
    for (const element of [...root.querySelectorAll(DROPPED)]) element.remove();
    for (const element of [root, ...root.querySelectorAll('*')]) {
        for (const attribute of [...element.attributes]) cleanAttribute(element, attribute);
        if (element.localName === 'a') followSafely(element);
        if (element.localName === 'style') element.textContent = withoutOutsideUrls(element.textContent ?? '');
    }
}

/** A style without `@import` and without addresses outside the document. */
export function withoutOutsideUrls(css: string): string {
    return css.replace(IMPORT, '').replace(OUTSIDE_URL, 'none');
}

function cleanAttribute(element: Element, attribute: Attr): void {
    const name = attribute.name.toLowerCase();
    if (name.startsWith('on')) element.removeAttribute(attribute.name);
    else if (name === 'style') element.setAttribute('style', withoutOutsideUrls(attribute.value));
    else if (LOADED.has(name) && !(element.localName === 'a' && name === 'href') && !OWN.test(attribute.value))
        element.removeAttribute(attribute.name);
}

/** `href` when it is a link a person may follow (a web page, a mail), else null. */
export function followableLink(href: string): string | null {
    return FOLLOWED.test(href) ? href.trim() : null;
}

/** A link of the document: kept when it leads to a web page, a mail or a place in the document. */
function followSafely(link: Element): void {
    const href = link.getAttribute('href') ?? '';
    if (/^\s*#/.test(href)) return;
    if (!FOLLOWED.test(href)) {
        link.removeAttribute('href');
        return;
    }
    link.setAttribute('target', '_blank');
    link.setAttribute('rel', 'noopener noreferrer');
}
