// A finger, not a mouse: phone specs use these (and `locator.tap()`), never `click()`.
// Long presses and swipes go through the DevTools protocol (`Input.dispatchTouchEvent`), which makes the browser's own
// gestures (a long press's `contextmenu`, scrolling): Chromium only. WebKit has no such protocol in Playwright, and
// iOS Safari sends no `contextmenu` anyway; specs needing them skip on WebKit with `needsTouchGestures`.
import { expect, test, type Locator, type Page } from '@playwright/test';

export function needsTouchGestures(browserName: string): void {
    test.skip(browserName !== 'chromium', 'long presses and swipes need the DevTools protocol (Chromium)');
}

async function centre(locator: Locator): Promise<{ x: number; y: number }> {
    await locator.scrollIntoViewIfNeeded();
    await uncovered(locator);
    const box = await locator.boundingBox();
    if (!box) throw new Error(`not on screen: ${locator}`);
    return { x: box.x + box.width / 2, y: box.y + box.height / 2 };
}

/**
 * Waits until a finger put on the centre of `locator` would touch it (or something inside it), as Playwright's `tap`
 * does: these gestures send their events to what is under that point. Tests share one administrator, so another
 * test's toast (a sync job done, a file deleted) can lie over the element for its 4.5 s: the press went to the toast
 * and the hold opened nothing (tags.spec.ts, menus.spec.ts under the full run's load). Covered once in place (a sticky
 * bar over a tall tile's centre: the location strip in landscape), the element is scrolled to the middle of the
 * screen, and the page left to come to rest (a scroll ends a held finger).
 */
export async function uncovered(locator: Locator, timeout = 15_000): Promise<void> {
    const covering = await locator.evaluate(
        (element, timeout) =>
            new Promise<string | null>((resolve) => {
                const until = performance.now() + timeout;
                let centred = false;
                let scrolled = -Infinity;
                const scroll = () => (scrolled = performance.now());
                addEventListener('scroll', scroll, { capture: true, passive: true });
                const done = (result: string | null) => {
                    removeEventListener('scroll', scroll, { capture: true });
                    resolve(result);
                };
                const check = () => {
                    const box = element.getBoundingClientRect();
                    const hit = document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2);
                    const clear = !hit || element.contains(hit) || hit.contains(element);
                    if (clear && performance.now() - scrolled >= 200) return done(null);
                    if (!clear && performance.now() > until)
                        return done(`${hit!.tagName.toLowerCase()}.${[...hit!.classList].join('.')}`);
                    if (!clear && !centred) {
                        centred = true;
                        element.scrollIntoView({ block: 'center', inline: 'center' });
                        scroll();
                    }
                    requestAnimationFrame(check);
                };
                check();
            }),
        timeout,
    );
    if (covering) throw new Error(`${locator} stayed covered by ${covering} for ${timeout} ms`);
}

/** When Android Chrome sends a long press's `contextmenu`, the finger still down. */
const LONG_PRESS_MS = 500;

/**
 * A finger held on `locator` for `ms`, then lifted, as on an Android phone: pointer and touch events from Chromium's
 * gesture pipeline (`Input.synthesizeTapGesture`: trusted, and no `click` after a long one, unlike raw
 * `Input.dispatchTouchEvent`), and at 500 ms a `contextmenu` whose `pointerType` is `touch`. Headless Chromium on
 * Windows sends no `contextmenu` for a held finger, so that one is dispatched from the page (untrusted: the app's
 * handlers can't tell; the browser's own menu can't be checked this way). Checked in harness.spec.ts.
 */
export async function longPress(page: Page, locator: Locator, ms = 800): Promise<void> {
    const point = await centre(locator);
    const cdp = await page.context().newCDPSession(page);
    try {
        const gesture = cdp.send('Input.synthesizeTapGesture', {
            ...point,
            duration: ms,
            tapCount: 1,
            gestureSourceType: 'touch',
        });
        await page.waitForTimeout(LONG_PRESS_MS);
        await page.evaluate(({ x, y }) => {
            const target = document.elementFromPoint(x, y);
            target?.dispatchEvent(
                new PointerEvent('contextmenu', {
                    bubbles: true,
                    cancelable: true,
                    composed: true,
                    clientX: x,
                    clientY: y,
                    pointerType: 'touch',
                    isPrimary: true,
                }),
            );
        }, point);
        await gesture;
    } finally {
        await cdp.detach();
    }
}

/**
 * A finger held on `locator` until its long press, then slid to `to` (page coordinates) without lifting, then lifted:
 * raw `Input.dispatchTouchEvent` (the moves of one touch, which a tap gesture can't make), with the long press's
 * `contextmenu` (`pointerType: 'touch'`) dispatched from the page at 500 ms, as `longPress` does; held still at `to`
 * for `holdAtEnd` ms before the lift. Chromium only.
 */
export async function holdAndSlide(
    page: Page,
    locator: Locator,
    to: { x: number; y: number },
    ms = 400,
    steps = 10,
    holdAtEnd = 0,
): Promise<void> {
    const from = await centre(locator);
    const cdp = await page.context().newCDPSession(page);
    try {
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [from] });
        await page.waitForTimeout(LONG_PRESS_MS);
        await page.evaluate(({ x, y }) => {
            document.elementFromPoint(x, y)?.dispatchEvent(
                new PointerEvent('contextmenu', {
                    bubbles: true,
                    cancelable: true,
                    composed: true,
                    clientX: x,
                    clientY: y,
                    pointerType: 'touch',
                    isPrimary: true,
                }),
            );
        }, from);
        for (let i = 1; i <= steps; i++) {
            await page.waitForTimeout(ms / steps);
            const point = { x: from.x + ((to.x - from.x) * i) / steps, y: from.y + ((to.y - from.y) * i) / steps };
            await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [point] });
        }
        if (holdAtEnd) await page.waitForTimeout(holdAtEnd);
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    } finally {
        await cdp.detach();
    }
}

/** A finger moved from `from` to `to` (page coordinates) in `steps` moves over about `ms`. */
export async function swipe(
    page: Page,
    from: { x: number; y: number },
    to: { x: number; y: number },
    ms = 300,
    steps = 12,
): Promise<void> {
    const cdp = await page.context().newCDPSession(page);
    try {
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [from] });
        for (let i = 1; i <= steps; i++) {
            await page.waitForTimeout(ms / steps);
            const point = { x: from.x + ((to.x - from.x) * i) / steps, y: from.y + ((to.y - from.y) * i) / steps };
            await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [point] });
        }
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    } finally {
        await cdp.detach();
    }
}

/**
 * Two fingers on `centre` (page coordinates), `from` px apart, moved to `to` px apart (further: zoom in; closer: zoom
 * out), side by side, over about `ms`. Chromium only (`Input.dispatchTouchEvent`; Playwright has no multi-touch on
 * WebKit).
 */
export async function pinch(
    page: Page,
    centre: { x: number; y: number },
    from: number,
    to: number,
    ms = 300,
    steps = 12,
): Promise<void> {
    const cdp = await page.context().newCDPSession(page);
    const fingers = (apart: number) => [
        { x: centre.x - apart / 2, y: centre.y, id: 0 },
        { x: centre.x + apart / 2, y: centre.y, id: 1 },
    ];
    try {
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: fingers(from) });
        for (let i = 1; i <= steps; i++) {
            await page.waitForTimeout(ms / steps);
            await cdp.send('Input.dispatchTouchEvent', {
                type: 'touchMove',
                touchPoints: fingers(from + ((to - from) * i) / steps),
            });
        }
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    } finally {
        await cdp.detach();
    }
}

/**
 * Taps `locator` once the page has settled after scrolling it into view (no scroll for 200 ms, its box the same over
 * two frames). WebKit (Playwright on Windows) sends a tap's `click` to what was under the finger before a scroll that
 * just happened (Playwright's own retry scrolls included): the touch events reach the ⋮ button, the click its tile.
 * The tap is `tapSteady`'s: WebKit under load also left a still dialog button "not stable" (stacks.spec.ts, 2026-12).
 */
export async function tapWhenSettled(page: Page, locator: Locator): Promise<void> {
    await settled(locator);
    await tapSteady(locator);
}

/**
 * A finger's tap (`tapWhenSettled`) on a touch screen, a click on the desktop project: for specs that run on both, so
 * that the phones' projects never get a mouse.
 */
export async function press(page: Page, locator: Locator): Promise<void> {
    if (await page.evaluate(() => 'ontouchstart' in window)) await tapWhenSettled(page, locator);
    else await locator.click(); // mouse: the desktop project has no touch screen
}

/**
 * `locator.tap()` that WebKit's load can't stop. Playwright taps once the element's box is the same over two animation
 * frames ("stable"); WebKit (Playwright on Windows) under a full run's load never got there for a still button
 * (accounts.spec.ts, iPhone, 2026-12): the tap waited until the test timed out; or its check itself never ended, the
 * call log stopping at "waiting for element to be visible, enabled and stable" (stacks.spec.ts' Delete, 2026-12).
 * After `wait` ms of either, the same checks are made here: visible, enabled, its box the same over two frames with no
 * scroll for 200 ms, nothing over its centre; then the tap is sent without Playwright's. Waiting for anything else
 * goes on as `tap()` does.
 */
export async function tapSteady(locator: Locator, wait = 5_000): Promise<void> {
    try {
        return await locator.tap({ timeout: wait });
    } catch (error) {
        // Waiting for something else (shown, enabled, uncovered): Playwright's own tap goes on waiting.
        if (!(error instanceof Error) || !stuckOnStable(error.message)) return await locator.tap();
        test.info().annotations.push({ type: 'tap not stable', description: `${locator}` });
    }
    await expect(locator).toBeVisible();
    await expect(locator).toBeEnabled();
    await settled(locator);
    await uncovered(locator);
    await locator.tap({ force: true });
}

/** A tap that timed out on "not stable", or inside the stability check (the last line of its call log). */
function stuckOnStable(message: string): boolean {
    // eslint-disable-next-line no-control-regex
    const plain = message.replace(/\u001b\[[0-9;]*m/g, '');
    return /not stable/.test(plain) || /waiting for element to be visible, enabled and stable\s*$/.test(plain);
}

/**
 * `locator` scrolled into view, the page still (no scroll for 200 ms, its box the same over two frames). A frame is an
 * animation frame or 50 ms, whichever comes first: WebKit (Playwright on Windows, software painting) under a full run's
 * load gave as few as 5 animation frames in 3 s (timers ran ~30 a second), and the wait never ended (2026-12).
 */
async function settled(locator: Locator): Promise<void> {
    await locator.scrollIntoViewIfNeeded();
    await locator.evaluate(
        (element) =>
            new Promise<void>((resolve) => {
                let last = performance.now();
                const scrolled = () => {
                    last = performance.now();
                };
                addEventListener('scroll', scrolled, { capture: true, passive: true });
                let box = element.getBoundingClientRect();
                const frame = () => {
                    const now = element.getBoundingClientRect();
                    const same =
                        now.x === box.x && now.y === box.y && now.width === box.width && now.height === box.height;
                    box = now;
                    if (same && performance.now() - last >= 200) {
                        removeEventListener('scroll', scrolled, { capture: true });
                        resolve();
                    } else {
                        next();
                    }
                };
                const next = () => {
                    let done = false;
                    const once = () => {
                        if (done) return;
                        done = true;
                        cancelAnimationFrame(animation);
                        clearTimeout(timer);
                        frame();
                    };
                    const animation = requestAnimationFrame(once);
                    const timer = setTimeout(once, 50);
                };
                next();
            }),
    );
}

/**
 * A finger held on `locator` for `ms` as iOS Safari reports it: pointer events and no `contextmenu` (the app opens its
 * menus itself after 650 ms, context-menu.ts `holdStart`). Sent from the page (Playwright has no held touch on WebKit):
 * untrusted, so it checks the app's handling in the engine, not iOS's own gestures (link previews, text selection).
 */
export async function holdLikeIos(page: Page, locator: Locator, ms = 800): Promise<void> {
    const lift = await pressLikeIos(page, locator);
    await page.waitForTimeout(ms);
    await lift();
}

/** A finger put down on `locator` as `holdLikeIos` does, held until the returned function lifts it (with its click). */
export async function pressLikeIos(page: Page, locator: Locator): Promise<() => Promise<void>> {
    // A scroll during the hold ends it, as a finger that moves: the page still first.
    await settled(locator);
    const point = await centre(locator);
    const init = { x: point.x, y: point.y };
    await page.evaluate(({ x, y }) => {
        const target = document.elementFromPoint(x, y)!;
        const init = {
            bubbles: true,
            cancelable: true,
            composed: true,
            clientX: x,
            clientY: y,
            pointerType: 'touch',
            pointerId: 41,
            isPrimary: true,
        };
        target.dispatchEvent(new PointerEvent('pointerdown', init));
        (window as unknown as { __held: Element }).__held = target;
    }, init);
    return () =>
        page.evaluate(({ x, y }) => {
            const target = (window as unknown as { __held: Element }).__held;
            const init = {
                bubbles: true,
                cancelable: true,
                composed: true,
                clientX: x,
                clientY: y,
                pointerType: 'touch',
                pointerId: 41,
                isPrimary: true,
            };
            target.dispatchEvent(new PointerEvent('pointerup', init));
            target.dispatchEvent(new MouseEvent('click', init));
        }, init);
}
