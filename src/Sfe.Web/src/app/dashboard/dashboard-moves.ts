/**
 * The changes Arrange makes to the dashboard's columns (lists of widget ids): each answers new columns, never
 * changing the ones given.
 */

/** `id` one place up (`delta` -1) or down (+1) in its column; at an end it stays. */
export function moveInColumn(columns: readonly string[][], id: string, delta: -1 | 1): string[][] {
    return columns.map((column) => {
        const index = column.indexOf(id);
        const target = index + delta;
        if (index < 0 || target < 0 || target >= column.length) return column;
        const moved = [...column];
        [moved[index], moved[target]] = [moved[target], moved[index]];
        return moved;
    });
}

/** `id` into the next column (the first after the last), at the same height or at the end. */
export function moveToNextColumn(columns: readonly string[][], id: string): string[][] {
    const from = columns.findIndex((column) => column.includes(id));
    if (from < 0 || columns.length < 2) return columns.map((column) => [...column]);
    const to = (from + 1) % columns.length;
    const index = columns[from].indexOf(id);
    return columns.map((column, i) => {
        if (i === from) return column.filter((other) => other !== id);
        if (i !== to) return column;
        const moved = [...column];
        moved.splice(Math.min(index, moved.length), 0, id);
        return moved;
    });
}

/** The columns without the card `id`. */
export function removeCard(columns: readonly string[][], id: string): string[][] {
    return columns.map((column) => column.filter((other) => other !== id));
}

/** `id` at the end of the shortest column (the first of those as short). */
export function addCard(columns: readonly string[][], id: string): string[][] {
    if (columns.some((column) => column.includes(id))) return columns.map((column) => [...column]);
    const lengths = columns.map((column) => column.length);
    const shortest = lengths.indexOf(Math.min(...lengths));
    return columns.map((column, i) => (i === shortest ? [...column, id] : column));
}
