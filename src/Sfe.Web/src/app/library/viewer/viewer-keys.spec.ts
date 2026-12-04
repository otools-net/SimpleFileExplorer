import { runViewerKey, ViewerKeyActions } from './viewer-keys';

function actions(state: Partial<Record<'zoomed' | 'zoomable' | 'playing' | 'showing' | 'editable', boolean>> = {}) {
    return {
        zoomed: () => state.zoomed ?? false,
        zoomable: () => state.zoomable ?? false,
        playing: () => state.playing ?? false,
        showing: () => state.showing ?? true,
        editable: () => state.editable ?? false,
        zoomOut: vi.fn(),
        toggleZoom: vi.fn(),
        go: vi.fn(),
        popOut: vi.fn(),
        openTags: vi.fn(),
        edit: vi.fn(),
        toggleSlideshow: vi.fn(),
    } satisfies ViewerKeyActions;
}

function key(name: string, init: KeyboardEventInit = {}): KeyboardEvent {
    return new KeyboardEvent('keydown', { key: name, ...init });
}

describe('runViewerKey', () => {
    it('steps through the files with the arrows', () => {
        const viewer = actions();

        expect(runViewerKey(key('ArrowLeft'), viewer)).toBe(true);
        expect(runViewerKey(key('ArrowRight'), viewer)).toBe(true);

        expect(viewer.go.mock.calls).toEqual([[-1], [1]]);
    });

    it('fits a zoomed picture back with Esc, and leaves Esc to the dialog otherwise', () => {
        const viewer = actions({ zoomed: true });
        expect(runViewerKey(key('Escape'), viewer)).toBe(true);
        expect(viewer.zoomOut).toHaveBeenCalled();

        expect(runViewerKey(key('Escape'), actions())).toBe(false);
    });

    it('zooms with Z only when there is something to zoom, and not with a modifier', () => {
        const viewer = actions({ zoomable: true });
        expect(runViewerKey(key('Z'), viewer)).toBe(true);
        expect(viewer.toggleZoom).toHaveBeenCalledTimes(1);

        expect(runViewerKey(key('z', { ctrlKey: true }), viewer)).toBe(false);
        expect(runViewerKey(key('z'), actions())).toBe(false);
    });

    it('pops a playing video out with W, opens the tags with T and the editor with E, when they apply', () => {
        const viewer = actions({ playing: true, editable: true });
        expect(runViewerKey(key('w'), viewer)).toBe(true);
        expect(runViewerKey(key('t'), viewer)).toBe(true);
        expect(runViewerKey(key('e'), viewer)).toBe(true);
        expect([viewer.popOut, viewer.openTags, viewer.edit].map((run) => run.mock.calls.length)).toEqual([1, 1, 1]);

        const nothing = actions({ showing: false });
        expect(['w', 't', 'e', 'x'].map((name) => runViewerKey(key(name), nothing))).toEqual([
            false,
            false,
            false,
            false,
        ]);
        expect(runViewerKey(key('t', { altKey: true }), viewer)).toBe(false);
    });

    it('starts the slideshow with P while a file is shown, not with a modifier', () => {
        const viewer = actions();
        expect(runViewerKey(key('P'), viewer)).toBe(true);
        expect(viewer.toggleSlideshow).toHaveBeenCalledTimes(1);

        expect(runViewerKey(key('p', { ctrlKey: true }), viewer)).toBe(false);
        expect(runViewerKey(key('p'), actions({ showing: false }))).toBe(false);
    });
});
