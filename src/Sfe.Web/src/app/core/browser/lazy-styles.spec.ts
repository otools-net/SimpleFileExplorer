import { TestBed } from '@angular/core/testing';
import { LazyStyles } from './lazy-styles';

/** The page's links to the editor's bundle. */
function editorLinks(): HTMLLinkElement[] {
    return [...document.head.querySelectorAll<HTMLLinkElement>('link[data-styles="editor"]')];
}

describe('LazyStyles', () => {
    // Spec files of a worker share the page (isolate: false), and another one may have linked the bundle already
    // with its own copy of this module: only the links these two loads add are counted.
    it('links a bundle once, with the version, and says when it is there', async () => {
        const styles = TestBed.inject(LazyStyles);
        const before = editorLinks().length;

        await Promise.all([styles.load('editor'), styles.load('editor')]);

        const links = editorLinks();
        expect(links.length - before).toBeLessThanOrEqual(1);
        expect(links.length).toBeGreaterThan(0);
        const link = links[links.length - 1];
        expect(link.rel).toBe('stylesheet');
        expect(link.getAttribute('href')).toMatch(/^editor\.css\?v=/);
    });
});
