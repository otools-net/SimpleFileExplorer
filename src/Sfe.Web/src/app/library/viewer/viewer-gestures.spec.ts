import { swipeStep, WheelSteps, wheelScroll } from './viewer-gestures';

function wheel(deltaY: number, init: WheelEventInit = {}): WheelEvent {
    return new WheelEvent('wheel', { deltaY, ...init });
}

describe('the viewer gestures', () => {
    it('adds up small wheel deltas to a step, then ignores the rest of the gesture until it pauses', () => {
        const steps = new WheelSteps();

        expect(steps.step(wheel(20), 0)).toBe(0);
        expect(steps.step(wheel(20), 10)).toBe(0);
        expect(steps.step(wheel(20), 20)).toBe(1);
        expect(steps.step(wheel(20), 100)).toBe(0);
        expect(steps.step(wheel(20), 300)).toBe(0);
        expect(steps.step(wheel(-60), 600)).toBe(-1);
    });

    it('counts a wheel notch in lines or pages as a full step, and lets notches move one after the other', () => {
        const steps = new WheelSteps();

        expect(steps.step(wheel(3, { deltaMode: 1 }), 0)).toBe(1);
        expect(steps.step(wheel(3, { deltaMode: 1 }), 100)).toBe(0);
        expect(steps.step(wheel(3, { deltaMode: 1 }), 400)).toBe(1);
        expect(steps.step(new WheelEvent('wheel', { deltaX: -80 }), 800)).toBe(-1);
    });

    it('scrolls a zoomed picture by the wheel, in lines as steps, sideways with Shift', () => {
        expect(wheelScroll(wheel(30, { deltaX: 5 }))).toEqual({ dx: 5, dy: 30 });
        expect(wheelScroll(wheel(2, { deltaMode: 1 }))).toEqual({ dx: 0, dy: 100 });
        expect(wheelScroll(wheel(30, { deltaX: 5, shiftKey: true }))).toEqual({ dx: 30, dy: 0 });
    });

    it('takes a long, mostly sideways finger move as a swipe: left to the next file, right to the previous', () => {
        expect(swipeStep({ clientX: 300, clientY: 100 }, { clientX: 200, clientY: 120 })).toBe(1);
        expect(swipeStep({ clientX: 200, clientY: 100 }, { clientX: 300, clientY: 90 })).toBe(-1);
        expect(swipeStep({ clientX: 200, clientY: 100 }, { clientX: 250, clientY: 100 })).toBe(0);
        expect(swipeStep({ clientX: 200, clientY: 100 }, { clientX: 300, clientY: 180 })).toBe(0);
    });
});
