import { LibraryItem } from '../../core/models/models';
import { parentPath } from '../../core/paths';
import { isPartial } from '../../files/partial-files';

/**
 * Files shown as one tile (agents/docs/features/picture-stacks.md): a camera's RAW file beside its JPEG or HEIC, a
 * Live Photo (the picture and its `.mov`), a phone's burst. Found from the names alone, among the files loaded.
 */
export interface Stack {
    /** The tile shown: the picture (a burst's cover). */
    cover: LibraryItem;
    /** Every file of the stack, the cover first, then the others in listing order. */
    parts: readonly LibraryItem[];
    kind: StackKind;
    /** A Live Photo's video, played when the tile is hovered or held. */
    motion: LibraryItem | null;
}

export type StackKind = 'raw' | 'live' | 'burst';

/** The stacks of a listing, by the path of each of their files. */
export type Stacks = ReadonlyMap<string, Stack>;

/** The pictures a pair is shown by, the first one found in this order. */
const COVERS = ['jpg', 'jpeg', 'heic', 'heif', 'hif'];
const RAWS = new Set(['cr2', 'cr3', 'nef', 'arw', 'dng', 'raf']);
/** A Live Photo's video; only a short one (an iPhone's lasts about 3 seconds), when its length is known. */
const MOTION = 'mov';
const MOTION_LONGEST_SECONDS = 10;
/**
 * A burst's pictures: `…_BURST<digits>…`. Google's phones name each one after the burst's start time (14 digits or
 * more, shared, with a varying prefix); others number them (fewer digits) after a shared prefix.
 */
const BURST = /^(.*?)_?BURST(\d+)/i;
const BURST_TIME_DIGITS = 14;
const BURST_COVER = /_COVER/i;

/** The stacks among `files` (in listing order); none for fewer than two files of a kind that stacks. */
export function findStacks(files: readonly LibraryItem[]): Stacks {
    const stacks = new Map<string, Stack>();
    const candidates = files.filter((file) => file.kind !== 'directory' && !isPartial(file));
    for (const group of groupBy(candidates, pairKey)) addStack(stacks, pairOf(group));
    const rest = candidates.filter((file) => !stacks.has(file.path));
    for (const group of groupBy(rest, burstKey)) addStack(stacks, burstOf(group));
    return stacks;
}

/**
 * `files` as the listing shows them: a stack once, where its first file is listed (so a tile doesn't jump when the
 * rest of it comes with a later page), the other files of stacks left out.
 */
export function foldStacks(files: readonly LibraryItem[], stacks: Stacks): LibraryItem[] {
    if (!stacks.size) return files as LibraryItem[];
    const shown: LibraryItem[] = [];
    const placed = new Set<Stack>();
    for (const file of files) {
        const stack = stacks.get(file.path);
        if (!stack) shown.push(file);
        else if (!placed.has(stack)) {
            placed.add(stack);
            shown.push(stack.cover);
        }
    }
    return shown;
}

/** `items` with every file of their stacks, each once, in their order (a stack's files where it is). */
export function withStackParts(items: readonly LibraryItem[], stacks: Stacks): LibraryItem[] {
    if (!stacks.size) return [...items];
    const seen = new Set<string>();
    const all: LibraryItem[] = [];
    for (const item of items)
        for (const part of stacks.get(item.path)?.parts ?? [item])
            if (!seen.has(part.path)) {
                seen.add(part.path);
                all.push(part);
            }
    return all;
}

function addStack(stacks: Map<string, Stack>, stack: Stack | null): void {
    if (stack) for (const part of stack.parts) stacks.set(part.path, stack);
}

function groupBy(files: readonly LibraryItem[], key: (file: LibraryItem) => string | null): LibraryItem[][] {
    const groups = new Map<string, LibraryItem[]>();
    for (const file of files) {
        const name = key(file);
        if (name === null) continue;
        const group = groups.get(name);
        if (group) group.push(file);
        else groups.set(name, [file]);
    }
    return [...groups.values()].filter((group) => group.length > 1);
}

/** Files of one folder with the same name before the extension, whatever the case. */
function pairKey(file: LibraryItem): string | null {
    const dot = file.name.lastIndexOf('.');
    if (dot <= 0) return null;
    return `${parentPath(file.path)}/${file.name.slice(0, dot)}`.toLowerCase();
}

/** A picture and its RAW files, its Live Photo video, or both; null when the group is no such pair. */
function pairOf(group: LibraryItem[]): Stack | null {
    const cover = COVERS.map((ext) => group.find((file) => extensionOf(file) === ext)).find(Boolean);
    if (!cover || cover.kind !== 'image') return null;
    const raws = group.filter((file) => RAWS.has(extensionOf(file)));
    const motion = group.find(isMotion) ?? null;
    const others = group.filter((file) => file === motion || raws.includes(file));
    if (!others.length) return null;
    return { cover, parts: [cover, ...others], kind: motion ? 'live' : 'raw', motion };
}

function isMotion(file: LibraryItem): boolean {
    return extensionOf(file) === MOTION && file.kind === 'video' && !((file.duration ?? 0) > MOTION_LONGEST_SECONDS);
}

/** Pictures of one folder from the same burst (see `BURST`). */
function burstKey(file: LibraryItem): string | null {
    const match = file.kind === 'image' ? BURST.exec(file.name) : null;
    if (!match) return null;
    const [, prefix, digits] = match;
    const burst = digits.length >= BURST_TIME_DIGITS ? digits : prefix;
    return `${parentPath(file.path)}/${burst}`.toLowerCase();
}

/** The cover named `…_COVER…`, else the first picture listed. */
function burstOf(group: LibraryItem[]): Stack {
    const cover = group.find((file) => BURST_COVER.test(file.name)) ?? group[0];
    return { cover, parts: [cover, ...group.filter((file) => file !== cover)], kind: 'burst', motion: null };
}

function extensionOf(file: LibraryItem): string {
    const dot = file.name.lastIndexOf('.');
    return dot < 0 ? '' : file.name.slice(dot + 1).toLowerCase();
}
