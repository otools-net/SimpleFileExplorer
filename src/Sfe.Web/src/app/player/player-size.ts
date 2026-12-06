// Room the control row needs at least: each button that stays with its gap, the position, the controls' side padding.
const BUTTON_WIDTH = 42;
const TIME_CHAR_WIDTH = 7.5;
const CONTROLS_PADDING = 28;

/**
 * The narrowest video player that shows the controls never leaving its row: play, mute, full screen, the "⋯" and
 * `position` (the time as shown), in pixels.
 */
export function playerMinWidth(position: string): number {
    return Math.ceil(CONTROLS_PADDING + 4 * BUTTON_WIDTH + 8 + position.length * TIME_CHAR_WIDTH);
}
