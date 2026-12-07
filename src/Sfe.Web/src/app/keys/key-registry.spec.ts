import { readFileSync } from 'node:fs';
import { EDITOR_KEYS } from '../editor/editor-key-bindings';
import { EditorKeyActions, runEditorKey } from '../editor/editor-keys';
import { READING_KEYS } from '../formats/reading/reading-key-bindings';
import { textSizeStep } from '../formats/reading/text-size-key';
import { VIEWER_KEYS } from '../library/viewer/viewer-key-bindings';
import { runViewerKey, ViewerKeyActions } from '../library/viewer/viewer-keys';
import { AUDIO_KEYS, PLAYER_KEYS } from '../player/player-key-bindings';
import { PlayerKeyActions, runPlayerKey } from '../player/player-keys';
import { KeyRegistry, pressed } from './key-binding';

/** Every key a handler could be asked about, with every mix of modifiers. */
const KEYS = [
    ...'abcdefghijklmnopqrstuvwxyz0123456789',
    ...Array.from({ length: 12 }, (_, index) => `F${index + 1}`),
    ...['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End', 'PageUp', 'PageDown', 'Tab'],
    ...[' ', 'Enter', 'Escape', 'Delete', 'Backspace', 'ContextMenu', '?', '/', '[', ']', '+', '=', '-', '_', '−'],
];
const MODIFIERS: KeyboardEventInit[] = [false, true].flatMap((ctrlKey) =>
    [false, true].flatMap((altKey) =>
        [false, true].flatMap((shiftKey) => [false, true].map((metaKey) => ({ ctrlKey, altKey, shiftKey, metaKey }))),
    ),
);

/** Every key and mix of modifiers, as a keydown on an element of the page (handlers read its target). */
function everyPress(): KeyboardEvent[] {
    const target = document.createElement('div');
    document.body.append(target);
    return KEYS.flatMap((key) =>
        MODIFIERS.map((modifiers) => {
            const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...modifiers });
            target.dispatchEvent(event);
            return event;
        }),
    );
}

/** Actions that say yes to every question (every key may act) and do nothing. */
function anything<T extends object>(): T {
    return new Proxy({} as T, { get: () => () => true });
}

/** The presses `handles` takes that no binding of `registry` declares. */
function undeclared(registry: KeyRegistry, handles: (event: KeyboardEvent) => boolean): string[] {
    return everyPress()
        .filter((event) => handles(event) && !Object.values(registry).some((binding) => pressed(event, binding)))
        .map((event) => describePress(event));
}

/** The bindings of `registry` that `handles` doesn't take when pressed (listed-only ones aside). */
function unused(registry: KeyRegistry, handles: (event: KeyboardEvent) => boolean): string[] {
    const presses = everyPress();
    return Object.entries(registry)
        .filter(([, binding]) => !binding.listedOnly)
        .filter(([, binding]) => !presses.some((event) => pressed(event, binding) && handles(event)))
        .map(([name]) => name);
}

function describePress(event: KeyboardEvent): string {
    const modifiers = ['ctrlKey', 'metaKey', 'altKey', 'shiftKey'] as const;
    return [...modifiers.filter((name) => event[name]), JSON.stringify(event.key)].join('+');
}

/** The players' callers refuse Ctrl, ⌘ and Alt before asking `runPlayerKey`. */
function playerHandles(actions: PlayerKeyActions): (event: KeyboardEvent) => boolean {
    return (event) =>
        !event.ctrlKey && !event.metaKey && !event.altKey && runPlayerKey(event.key.toLowerCase(), actions);
}

/** An audio file's player: no picture, so no full screen, frame or cinema mode. */
function audioActions(): PlayerKeyActions {
    const all = anything<PlayerKeyActions>();
    return {
        speedMenuOpen: all.speedMenuOpen,
        closeSpeedMenu: all.closeSpeedMenu,
        togglePlay: all.togglePlay,
        stepSeek: all.stepSeek,
        toggleMute: all.toggleMute,
        toggleLoop: all.toggleLoop,
    };
}

describe('key registries', () => {
    const areas: [string, KeyRegistry, (event: KeyboardEvent) => boolean][] = [
        ['viewer', VIEWER_KEYS, (event) => runViewerKey(event, anything<ViewerKeyActions>())],
        ['video player', PLAYER_KEYS, playerHandles(anything<PlayerKeyActions>())],
        ['audio player', AUDIO_KEYS, playerHandles(audioActions())],
        ['picture editor', EDITOR_KEYS, (event) => runEditorKey(event, anything<EditorKeyActions>())],
        ['text size', READING_KEYS, (event) => textSizeStep(event) !== null],
    ];

    for (const [area, registry, handles] of areas) {
        it(`the ${area} takes no key that its registry doesn't declare`, () => {
            expect(undeclared(registry, handles)).toEqual([]);
        });
    }

    it('every binding of the pure handlers is taken by its handler', () => {
        const viewerOwn = Object.fromEntries(
            Object.entries(VIEWER_KEYS).filter(([name]) =>
                ['previous', 'next', 'close', 'zoom', 'popOut', 'tags', 'edit', 'slideshow'].includes(name),
            ),
        );

        expect(unused(viewerOwn, areas[0][2])).toEqual([]);
        expect(unused(PLAYER_KEYS, areas[1][2])).toEqual([]);
        expect(unused(AUDIO_KEYS, areas[2][2])).toEqual([]);
        expect(unused(EDITOR_KEYS, areas[3][2])).toEqual([]);
        expect(unused(READING_KEYS, areas[4][2])).toEqual([]);
    });

    it('key handlers compare no key by its name: they read it from a registry', () => {
        const handlers = [
            'app.ts',
            'keys/shortcuts.service.ts',
            'menus/context-menu.service.ts',
            'library/library-page-keys.ts',
            'library/folder-tree/folder-tree-keys.ts',
            'library/timeline/timeline.component.ts',
            'library/viewer/viewer-keys.ts',
            'library/viewer/viewer-item-keys.ts',
            'library/marks/file-marks.service.ts',
            'library/viewer/slideshow/slideshow.component.ts',
            'player/player-keys.ts',
            'player/video-player.component.ts',
            'player/audio-player.component.ts',
            'editor/editor-keys.ts',
            'formats/reading/text-size-key.ts',
            'formats/text/text-session.ts',
            'formats/text/text-view.component.ts',
            'keys/palette/command-palette.component.ts',
            'player/mini/mini-player-keys.ts',
            'player/mini/mini-player.component.ts',
        ];
        const literal = /\bkey\s*[!=]==\s*'|'\s*[!=]==\s*(?:event\.)?key\b|case\s+'[^']*'\s*:|\.key\.startsWith\(/;

        const found = handlers.filter((file) =>
            readFileSync(`src/app/${file}`, 'utf8')
                .split('\n')
                .some((line) => literal.test(line)),
        );

        expect(found).toEqual([]);
    });
});
