import { TestBed } from '@angular/core/testing';
import { LazyStyles } from './lazy-styles';

describe('LazyStyles', () => {
    it('links a bundle once, with the version, and says when it is there', async () => {
        const styles = TestBed.inject(LazyStyles);

        await Promise.all([styles.load('editor'), styles.load('editor')]);

        const links = document.head.querySelectorAll<HTMLLinkElement>('link[data-styles="editor"]');
        expect(links.length).toBe(1);
        expect(links[0].rel).toBe('stylesheet');
        expect(links[0].getAttribute('href')).toMatch(/^editor\.css\?v=/);
    });
});
