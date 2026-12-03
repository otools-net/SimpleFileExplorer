import { DestroyRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ApiMock, loadConfig, mockApi, testProviders } from '../../testing/fakes';
import { HoverPlayer, TrickplayHoverService } from './trickplay-hover.service';

let api: ApiMock;

/** A player that always has something to play, recording what it plays and stops. */
function fakePlayer(): HoverPlayer & { played: string[]; stopped: string[]; on: boolean } {
    const player = {
        played: [] as string[],
        stopped: [] as string[],
        on: true,
        enabled: () => player.on,
        ready: async () => true,
        isReady: () => true,
        play: (_container: HTMLElement, path: string) => {
            player.played.push(path);
            return () => player.stopped.push(path);
        },
    };
    return player;
}

/** A card with a link, hover-attached for `path`; `destroy` stops it listening. */
function card(service: TrickplayHoverService, path: string, player: HoverPlayer) {
    const element = document.body.appendChild(document.createElement('div'));
    const link = element.appendChild(document.createElement('a'));
    const callbacks: (() => void)[] = [];
    const destroyRef = { onDestroy: (callback: () => void) => callbacks.push(callback) } as unknown as DestroyRef;
    service.attach(
        element,
        () => element,
        () => path,
        destroyRef,
        player,
    );
    const destroy = () => {
        callbacks.forEach((callback) => callback());
        element.remove();
    };
    return { element, link, destroy };
}

function pointer(target: EventTarget, type: string, init: { touch?: boolean; x?: number; y?: number } = {}) {
    const event = Object.assign(
        new MouseEvent(type, { clientX: init.x ?? 0, clientY: init.y ?? 0, cancelable: true }),
        {
            pointerType: init.touch ? 'touch' : 'mouse',
            isPrimary: true,
        },
    );
    target.dispatchEvent(event);
    return event;
}

describe('TrickplayHoverService.attach', () => {
    let service: TrickplayHoverService;

    beforeEach(async () => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
        service = TestBed.inject(TrickplayHoverService);
        vi.useFakeTimers();
    });

    afterEach(() => {
        vi.useRealTimers();
        vi.restoreAllMocks();
    });

    it('marks the card, plays after the hover delay and stops when the mouse leaves', async () => {
        const player = fakePlayer();
        const { element, destroy } = card(service, 'a.mp4', player);

        expect(element.classList.contains('trickplay-holdable')).toBe(true);
        pointer(element, 'pointerenter');
        await vi.advanceTimersByTimeAsync(250);
        expect(player.played).toEqual([]);
        await vi.advanceTimersByTimeAsync(100);
        expect(player.played).toEqual(['a.mp4']);

        pointer(element, 'pointerleave');
        expect(player.stopped).toEqual(['a.mp4']);
        destroy();
    });

    it('plays nothing when the mouse leaves before the delay, or when the player is off', async () => {
        const player = fakePlayer();
        const { element, destroy } = card(service, 'a.mp4', player);

        pointer(element, 'pointerenter');
        pointer(element, 'pointerleave');
        player.on = false;
        pointer(element, 'pointerenter');
        await vi.advanceTimersByTimeAsync(1000);

        expect(player.played).toEqual([]);
        destroy();
    });

    it('plays one preview at a time across the cards', async () => {
        const player = fakePlayer();
        const first = card(service, 'a.mp4', player);
        const second = card(service, 'b.mp4', player);

        pointer(first.element, 'pointerenter');
        await vi.advanceTimersByTimeAsync(400);
        pointer(second.element, 'pointerenter');
        await vi.advanceTimersByTimeAsync(400);

        expect(player.played).toEqual(['a.mp4', 'b.mp4']);
        expect(player.stopped).toEqual(['a.mp4']);
        first.destroy();
        second.destroy();
    });

    it('a held finger plays after the hold delay; lifting it stops and drops the click that follows', async () => {
        const player = fakePlayer();
        const { element, link, destroy } = card(service, 'a.mp4', player);

        pointer(element, 'pointerdown', { touch: true });
        await vi.advanceTimersByTimeAsync(300);
        expect(player.played).toEqual([]);
        await vi.advanceTimersByTimeAsync(100);
        expect(player.played).toEqual(['a.mp4']);
        const menu = new MouseEvent('contextmenu', { cancelable: true });
        element.dispatchEvent(menu);
        expect(menu.defaultPrevented).toBe(true);

        pointer(element, 'pointerup', { touch: true });
        expect(player.stopped).toEqual(['a.mp4']);
        const dropped = new MouseEvent('click', { bubbles: true, cancelable: true });
        link.dispatchEvent(dropped);
        expect(dropped.defaultPrevented).toBe(true);
        const next = new MouseEvent('click', { bubbles: true, cancelable: true });
        link.dispatchEvent(next);
        expect(next.defaultPrevented).toBe(false);
        destroy();
    });

    it('lets the click through once the time after a hold is over', async () => {
        const player = fakePlayer();
        const { element, link, destroy } = card(service, 'a.mp4', player);

        pointer(element, 'pointerdown', { touch: true });
        await vi.advanceTimersByTimeAsync(400);
        pointer(element, 'pointercancel', { touch: true });
        await vi.advanceTimersByTimeAsync(700);
        const click = new MouseEvent('click', { bubbles: true, cancelable: true });
        link.dispatchEvent(click);

        expect(click.defaultPrevented).toBe(false);
        destroy();
    });

    it('a finger sliding before the hold delay is a scroll: nothing plays', async () => {
        const player = fakePlayer();
        const { element, destroy } = card(service, 'a.mp4', player);

        pointer(element, 'pointerdown', { touch: true, x: 10, y: 10 });
        pointer(element, 'pointermove', { touch: true, x: 14, y: 14 });
        pointer(element, 'pointermove', { touch: true, x: 10, y: 30 });
        await vi.advanceTimersByTimeAsync(1000);

        expect(player.played).toEqual([]);
        destroy();
    });

    it('a short tap plays nothing, and its click opens the link; touches ignore the mouse events', async () => {
        const player = fakePlayer();
        const { element, link, destroy } = card(service, 'a.mp4', player);

        pointer(element, 'pointerenter', { touch: true });
        pointer(element, 'pointerdown', { touch: true });
        pointer(element, 'pointerup', { touch: true });
        const click = new MouseEvent('click', { bubbles: true, cancelable: true });
        link.dispatchEvent(click);
        const menu = new MouseEvent('contextmenu', { cancelable: true });
        element.dispatchEvent(menu);
        await vi.advanceTimersByTimeAsync(1000);

        expect(player.played).toEqual([]);
        expect(click.defaultPrevented).toBe(false);
        expect(menu.defaultPrevented).toBe(false);
        destroy();
    });

    it('a click on the link stops the mouse preview; nothing plays once the card is destroyed', async () => {
        const player = fakePlayer();
        const { element, link, destroy } = card(service, 'a.mp4', player);

        pointer(element, 'pointerenter');
        await vi.advanceTimersByTimeAsync(400);
        link.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));
        expect(player.stopped).toEqual(['a.mp4']);

        destroy();
        pointer(element, 'pointerenter');
        await vi.advanceTimersByTimeAsync(400);
        expect(player.played).toEqual(['a.mp4']);
    });
});
