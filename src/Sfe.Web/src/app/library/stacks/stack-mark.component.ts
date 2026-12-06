import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { Stack } from './stack-rules';

/**
 * The mark of a tile or row that stands for several files (picture-stacks.md): how many, and in its hint what they
 * are and that what is done to the tile is done to all of them.
 */
@Component({
    selector: 'span[sfeStackMark]',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'badge stack-mark', translate: 'no', '[title]': 'hint()' },
    template: `<svg sfeIcon="stack"></svg>{{ sfeStackMark().parts.length }}`,
})
export class StackMarkComponent {
    readonly sfeStackMark = input.required<Stack>();

    protected readonly hint = computed(() => stackHint(this.sfeStackMark()));
}

/** What the files of `stack` are, and that what is done to its tile is done to all of them. */
export function stackHint(stack: Stack): string {
    const names = stack.parts.map((part) => part.name).join(', ');
    const all = $localize`What you do to this tile, such as moving or deleting it, is done to all of these files.`;
    return `${stackWhat(stack, names)} ${all}`;
}

function stackWhat(stack: Stack, names: string): string {
    if (stack.kind === 'live')
        return $localize`A Live Photo: the picture and its short video (${names}:names:), shown as one tile.`;
    if (stack.kind === 'burst')
        return $localize`A burst of ${stack.parts.length}:count: pictures, shown as one tile by its cover picture.`;
    return $localize`A picture and its camera RAW file (${names}:names:), shown as one tile.`;
}
