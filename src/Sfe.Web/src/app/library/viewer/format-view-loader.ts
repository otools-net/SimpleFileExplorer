import { effect, signal, Type, untracked } from '@angular/core';
import { FileFormat } from '../../formats/formats';

/**
 * The component of the format shown, loaded the first time one of its files is shown (made by `ViewerComponent`, in
 * its injection context: it runs an effect).
 */
export class FormatViewLoader {
    /** The component of the format shown, once loaded. */
    readonly component = signal<Type<unknown> | null>(null);
    readonly failed = signal(false);

    constructor(format: () => FileFormat | null) {
        effect(() => {
            const shown = format();
            const view = shown?.view;
            untracked(() => {
                this.failed.set(false);
                if (!view || !('load' in view)) {
                    this.component.set(null);
                    return;
                }
                void view.load().then(
                    (component) => {
                        if (format() === shown) this.component.set(component);
                    },
                    () => {
                        if (format() === shown) this.failed.set(true);
                    },
                );
            });
        });
    }
}
