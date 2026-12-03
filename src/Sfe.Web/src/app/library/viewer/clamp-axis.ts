/**
 * Where a picture of `size` goes along one side of a stage `room` long: centred if it fits, else never leaving a gap.
 */
export function clampAxis(position: number, room: number, size: number): number {
    return size <= room ? (room - size) / 2 : Math.min(0, Math.max(room - size, position));
}
