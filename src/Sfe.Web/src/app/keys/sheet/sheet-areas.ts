/** The areas whose keys the sheet lists, `global` last. */
export type SheetArea = 'listing' | 'tree' | 'viewer' | 'slideshow' | 'video' | 'audio' | 'text' | 'editor' | 'global';

/** An area and the element showing it. */
const AREA_ELEMENTS: readonly (readonly [SheetArea, string])[] = [
    ['editor', 'sfe-image-editor dialog[open]'],
    ['slideshow', 'sfe-slideshow'],
    ['video', 'sfe-video-player'],
    ['audio', 'sfe-audio-player'],
    ['text', 'sfe-text-view'],
    ['viewer', 'sfe-viewer dialog[open]'],
    ['listing', 'sfe-library-page'],
    ['tree', 'sfe-folder-tree'],
];

/**
 * The areas shown in `root`, most specific first, then the global keys. The picture editor hides everything else;
 * the viewer hides the listing and the folder tree behind it (and what an area inside a closed dialog has is not
 * shown).
 */
export function shownAreas(root: ParentNode = document): SheetArea[] {
    const shown = AREA_ELEMENTS.filter(([, selector]) =>
        [...root.querySelectorAll(selector)].some((element) => !element.closest('dialog:not([open])')),
    ).map(([area]) => area);
    if (shown.includes('editor')) return ['editor', 'global'];
    if (shown.includes('viewer')) return [...shown.filter((area) => area !== 'listing' && area !== 'tree'), 'global'];
    return [...shown, 'global'];
}
