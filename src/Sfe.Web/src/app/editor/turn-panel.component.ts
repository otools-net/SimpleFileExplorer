import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { IconComponent } from '../shared/icon.component';
import { FlipOperation, RotateOperation } from './edits';

/** One button of the rotate and flip tool: the edit it makes at once, its icon, its name and its hint. */
interface TurnButton {
    edit: RotateOperation | FlipOperation;
    icon: string;
    label: string;
    hint: string;
}

/**
 * The rotate and flip tool's options: a quarter turn left or right, a mirror left to right or top to bottom. Each
 * button makes its edit at once (`edit`), which Undo takes back.
 */
@Component({
    selector: 'sfe-turn-panel',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { style: 'display: contents' },
    template: `
        @for (button of buttons; track button.icon) {
            <button
                type="button"
                class="button small editor-option-button"
                [attr.data-turn]="button.icon"
                [title]="button.hint"
                [disabled]="!ready()"
                (click)="edit.emit(button.edit)"
            >
                <svg [sfeIcon]="button.icon"></svg>
                <span>{{ button.label }}</span>
            </button>
        }
    `,
})
export class TurnPanelComponent {
    /** The picture is loaded: the buttons can be used. */
    readonly ready = input(false);
    readonly edit = output<RotateOperation | FlipOperation>();

    protected readonly buttons: readonly TurnButton[] = [
        {
            edit: { kind: 'rotate', turns: 3 },
            icon: 'rotate-left',
            label: $localize`Rotate left`,
            hint: $localize`Turn the picture a quarter turn to the left.`,
        },
        {
            edit: { kind: 'rotate', turns: 1 },
            icon: 'rotate-right',
            label: $localize`Rotate right`,
            hint: $localize`Turn the picture a quarter turn to the right.`,
        },
        {
            edit: { kind: 'flip', axis: 'horizontal' },
            icon: 'flip-horizontal',
            label: $localize`Flip horizontally`,
            hint: $localize`Mirror the picture from left to right.`,
        },
        {
            edit: { kind: 'flip', axis: 'vertical' },
            icon: 'flip-vertical',
            label: $localize`Flip vertically`,
            hint: $localize`Mirror the picture from top to bottom.`,
        },
    ];
}
