import { ItemCommandId } from './item-scope';

/**
 * The hints of the commands that act on every file of a stack (picture-stacks.md), when its tile's menu opens without
 * a selection: they name the files of the stack, not "the selected items". `count` is two or more.
 */
const TITLES: Partial<Record<ItemCommandId, (count: number) => string>> = {
    cut: (count) => $localize`Keep the ${count}:count: files of this stack, to move them into another folder with \
Paste (Ctrl+X).`,
    copy: (count) => $localize`Keep the ${count}:count: files of this stack, to copy them into another folder with \
Paste (Ctrl+C).`,
    moveTo: (count) => $localize`Move the ${count}:count: files of this stack to another folder, which you pick next.`,
    copyTo: (count) =>
        $localize`Copy the ${count}:count: files of this stack into another folder, which you pick next.`,
    rename: (count) => $localize`Rename the ${count}:count: files of this stack together (F2).`,
    tags: (count) => $localize`Add or remove tags on the ${count}:count: files of this stack.`,
    download: (count) => $localize`Save the ${count}:count: files of this stack to this device, in one zip file.`,
    share: (count) => $localize`Make a link that lets people without an account see the ${count}:count: files of \
this stack.`,
    delete: (count) => $localize`Delete the ${count}:count: files of this stack (Delete). SFE asks you first.`,
};

/** The hint of command `id` on a stack of `count` files; null when the command keeps its own. */
export function stackTitle(id: string, count: number): string | null {
    return TITLES[id as ItemCommandId]?.(count) ?? null;
}
