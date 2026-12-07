import { MarkdownLinks, renderMarkdown } from '../../formats/markdown/markdown';

/**
 * A file's description rendered as the Markdown viewer renders documents (agents/docs/features/markdown-viewer.md):
 * no HTML of its own, sanitised, links rewritten. A description is shown beside other content, so it gets less:
 * images of other sites stay placeholders for good (nothing in it reaches another site), headings get no ids (the
 * page around may have its own), and every link opens in a new tab, so the viewer or the listing stays where it is.
 * Relative links and pictures are read from the described file's folder.
 */
export function renderNote(text: string, filePath: string, links: MarkdownLinks): DocumentFragment {
    const { fragment } = renderMarkdown(text, filePath, links);
    for (const heading of fragment.querySelectorAll('h1, h2, h3, h4, h5, h6')) heading.removeAttribute('id');
    for (const anchor of fragment.querySelectorAll<HTMLAnchorElement>('a')) {
        delete anchor.dataset['anchor'];
        delete anchor.dataset['path'];
        if (anchor.getAttribute('href')?.startsWith('#')) {
            anchor.removeAttribute('href');
            continue;
        }
        if (!anchor.hasAttribute('href')) continue;
        anchor.target = '_blank';
        if (!anchor.rel) anchor.rel = 'noopener';
    }
    return fragment;
}

/** The first line of a description with its Markdown marks taken off: what a folded description shows of it. */
export function noteFirstLine(text: string): string {
    const line = text.split('\n').find((part) => part.trim()) ?? '';
    return line
        .replace(/^\s*(?:#{1,6}\s+|>\s*|[-*+]\s+|\d+[.)]\s+)/, '')
        .replace(/!?\[([^\]]*)\]\([^)]*\)/g, '$1')
        .replace(/[*_`~]+/g, '')
        .trim();
}
