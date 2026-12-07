/** The areas whose keys the sheet lists, `global` last. */
export type SheetArea =
    | 'listing'
    | 'timeline'
    | 'tree'
    | 'viewer'
    | 'slideshow'
    | 'video'
    | 'audio'
    | 'text'
    | 'editor'
    | 'mini'
    | 'global';

/** An area and the element showing it. */
const AREA_ELEMENTS: readonly (readonly [SheetArea, string])[] = [
    ['editor', 'sfe-image-editor dialog[open]'],
    ['slideshow', 'sfe-slideshow'],
    ['video', 'sfe-video-player'],
    ['audio', 'sfe-audio-player'],
    ['text', 'sfe-text-view'],
    ['viewer', 'sfe-viewer dialog[open]'],
    ['listing', 'sfe-library-page'],
    ['timeline', 'sfe-timeline'],
    ['tree', 'sfe-folder-tree'],
    ['mini', 'sfe-mini-player:not([hidden])'],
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
    const behind = ['listing', 'timeline', 'tree', 'mini'];
    if (shown.includes('viewer')) return [...shown.filter((area) => !behind.includes(area)), 'global'];
    return [...shown, 'global'];
}
