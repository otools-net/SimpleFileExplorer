import { sanitiseRendered, withoutOutsideUrls } from './rendered-document';

function rendered(html: string): HTMLElement {
    // An inert document: nothing in it loads while the test builds it.
    const root = document.implementation.createHTMLDocument('').createElement('div');
    root.innerHTML = html;
    sanitiseRendered(root);
    return root;
}

describe('sanitiseRendered', () => {
    it('removes what runs, loads or sends something', () => {
        const root = rendered(
            '<p>Text</p><script>alert(1)</script><iframe src="https://example.com/"></iframe>' +
                '<object data="https://example.com/x"></object>' +
                '<link rel="stylesheet" href="https://example.com/a.css">' +
                '<form action="https://example.com/"><input name="x"></form><base href="https://example.com/">',
        );
        expect(root.innerHTML).toBe('<p>Text</p>');
    });

    it('keeps pictures of the document itself and drops those of another site', () => {
        const root = rendered(
            '<img id="own" src="data:image/png;base64,AAAA"><img id="blob" src="blob:http://nas/1">' +
                '<img id="remote" src="https://example.com/track.png" srcset="https://example.com/2.png 2x">' +
                '<svg><image id="svg" href="https://example.com/x.png"></image></svg>',
        );
        expect(root.querySelector('#own')?.getAttribute('src')).toMatch(/^data:image/);
        expect(root.querySelector('#blob')?.getAttribute('src')).toMatch(/^blob:/);
        expect(root.querySelector('#remote')?.hasAttribute('src')).toBe(false);
        expect(root.querySelector('#remote')?.hasAttribute('srcset')).toBe(false);
        expect(root.querySelector('#svg')?.hasAttribute('href')).toBe(false);
    });

    it('takes event handlers and outside addresses out of styles', () => {
        const root = rendered(
            '<p id="p" onclick="alert(1)" style="color: red; background: url(https://example.com/x.png)">x</p>' +
                '<style>@import url("https://example.com/f.css"); ' +
                ".a { background: url('data:image/png;base64,AA') }" +
                '@font-face { src: url(https://example.com/f.woff) }</style>',
        );
        const p = root.querySelector('#p')!;
        expect(p.hasAttribute('onclick')).toBe(false);
        expect(p.getAttribute('style')).toBe('color: red; background: none');
        const css = root.querySelector('style')!.textContent!;
        expect(css).not.toContain('example.com');
        expect(css).toContain("url('data:image/png;base64,AA')");
    });

    it('opens the links to web pages in a tab of their own, keeps places in the document, drops the rest', () => {
        const root = rendered(
            '<a id="web" href="https://example.com/hut">hut</a><a id="here" href="#part2">part</a>' +
                '<a id="script" href="javascript:alert(1)">x</a><a id="file" href="file:///c:/x">y</a>',
        );
        expect(root.querySelector('#web')?.getAttribute('target')).toBe('_blank');
        expect(root.querySelector('#web')?.getAttribute('rel')).toBe('noopener noreferrer');
        expect(root.querySelector('#here')?.getAttribute('href')).toBe('#part2');
        expect(root.querySelector('#script')?.hasAttribute('href')).toBe(false);
        expect(root.querySelector('#file')?.hasAttribute('href')).toBe(false);
    });

    it('leaves the addresses of the document itself in styles', () => {
        expect(withoutOutsideUrls('a { b: url(blob:http://nas/1); c: url(#g) }')).toBe(
            'a { b: url(blob:http://nas/1); c: url(#g) }',
        );
    });
});
